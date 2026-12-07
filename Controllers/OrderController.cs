using Microsoft.AspNetCore.SignalR;
using RestaurantQR.Hubs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RestaurantQR.Data;
using RestaurantQR.Helpers;
using RestaurantQR.Models;
using RestaurantQR.ViewModels;

namespace RestaurantQR.Controllers
{
    [AllowAnonymous]
    public class OrderController : Controller
    {
        private const string CartKey =
            "RestaurantQR_Cart";

        private readonly ApplicationDbContext _context;

        private readonly IHubContext<OrderHub> _orderHub;


        public OrderController(
            ApplicationDbContext context,
            IHubContext<OrderHub> orderHub)
        {
            _context = context;
            _orderHub = orderHub;
        }


        private CartViewModel? GetCart()
        {
            return HttpContext.Session
                .GetObject<CartViewModel>(CartKey);
        }


        // =====================================================
        // CHECKOUT
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Checkout()
        {
            var cart = GetCart();

            if (cart == null ||
                !cart.Items.Any())
            {
                return RedirectToAction(
                    "Index",
                    "Cart");
            }

            // =================================================
            // MENU ONLY MODE CHECK
            // =================================================

            var restaurant =
                await _context.Restaurants
                    .AsNoTracking()
                    .FirstOrDefaultAsync(r =>
                        r.Id == cart.RestaurantId);

            if (restaurant?.MenuOnlyMode == true)
            {
                HttpContext.Session.Remove(CartKey);

                return RedirectToAction(
                    "Index",
                    "Menu",
                    new
                    {
                        id = cart.QRToken
                    });
            }

            var previousCustomer =
                HttpContext.Session
                    .GetObject<CustomerDetailsViewModel>(
                        "RestaurantQR_CustomerDetails");

            var currentOrderId = HttpContext.Session.GetInt32("RestaurantQR_CurrentOrderId");
            var currentOrder = currentOrderId.HasValue
                ? await _context.Orders.AsNoTracking().FirstOrDefaultAsync(o =>
                    o.Id == currentOrderId.Value &&
                    o.CustomerSessionId == HttpContext.Session.Id &&
                    o.RestaurantId == cart.RestaurantId &&
                    o.RestaurantTableId == cart.TableId &&
                    o.Status != OrderStatus.Completed &&
                    o.Status != OrderStatus.Cancelled)
                : null;

            var model =
                new CheckoutViewModel
                {
                    Cart = cart,
                    CustomerName = currentOrder?.CustomerName ?? previousCustomer?.CustomerName ?? string.Empty,
                    CustomerPhone = currentOrder?.CustomerPhone ?? previousCustomer?.CustomerPhone ?? string.Empty
                };

            return View(model);
        }

        // =====================================================
        // PLACE ORDER
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PlaceOrder(
            CheckoutViewModel model)
        {
            var cart = GetCart();


            if (cart == null ||
                !cart.Items.Any())
            {
                return RedirectToAction(
                    "Index",
                    "Cart");
            }


            // =================================================
            // VALIDATE TABLE
            // =================================================

            var table =
                await _context.RestaurantTables
                    .Include(t => t.Restaurant)
                    .FirstOrDefaultAsync(t =>
                        t.Id == cart.TableId &&
                        t.RestaurantId ==
                            cart.RestaurantId &&
                        t.IsActive &&
                        t.Restaurant.IsActive);


            if (table == null)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "This table is currently unavailable.");


                model.Cart = cart;


                return View(
                    "Checkout",
                    model);
            }

            // =================================================
            // VALIDATE CUSTOMER DETAILS AT CHECKOUT
            // =================================================

            var normalizedPhone = NormalizeCustomerPhone(model.CustomerPhone);

            if (normalizedPhone == null)
            {
                ModelState.AddModelError(
                    nameof(model.CustomerPhone),
                    "Enter a valid phone number with 7 to 15 digits.");
            }

            if (!ModelState.IsValid)
            {
                model.Cart = cart;
                return View("Checkout", model);
            }

            model.CustomerName = model.CustomerName.Trim();
            model.CustomerPhone = normalizedPhone!;

            // =================================================
            // MENU ONLY MODE CHECK
            // =================================================

            if (table.Restaurant.MenuOnlyMode)
            {
                HttpContext.Session.Remove(CartKey);

                return BadRequest(
                    "Online ordering is disabled for this restaurant. Please tell your order to the waiter.");
            }


            // =================================================
            // GET MENU ITEMS
            // =================================================

            var requestedMenuItemIds =
                cart.Items
                    .Select(i => i.MenuItemId)
                    .Distinct()
                    .ToList();


            var currentMenuItems =
                await _context.MenuItems
                    .Include(m => m.Category)
                    .Include(m => m.Options)
                    .Where(m =>
                        requestedMenuItemIds.Contains(m.Id) &&
                        m.IsAvailable &&
                        m.Category.IsActive &&
                        m.Category.RestaurantId ==
                            cart.RestaurantId)
                    .ToListAsync();


            if (currentMenuItems.Count !=
                requestedMenuItemIds.Count)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "One or more cart items are no longer available.");


                model.Cart = cart;


                return View(
                    "Checkout",
                    model);
            }


            // =================================================
            // CREATE ORDER
            // =================================================

            var sessionId =
                HttpContext.Session.Id;


            var existingOrderId = HttpContext.Session.GetInt32("RestaurantQR_CurrentOrderId");
            var order = existingOrderId.HasValue
                ? await _context.Orders.Include(o => o.Items).FirstOrDefaultAsync(o =>
                    o.Id == existingOrderId.Value &&
                    o.CustomerSessionId == sessionId &&
                    o.RestaurantId == cart.RestaurantId &&
                    o.RestaurantTableId == cart.TableId &&
                    o.Status != OrderStatus.Completed &&
                    o.Status != OrderStatus.Cancelled)
                : null;

            var isAdditionalOrder = order != null;

            if (existingOrderId.HasValue && !isAdditionalOrder)
            {
                HttpContext.Session.Remove("RestaurantQR_CurrentOrderId");
            }

            if (order == null)
            {
                order = new Order
                {
                    OrderNumber = GenerateOrderNumber(),
                    TrackingToken = Guid.NewGuid().ToString("N"),
                    RestaurantId = cart.RestaurantId,
                    RestaurantTableId = cart.TableId,
                    CustomerSessionId = sessionId,
                    CustomerName = model.CustomerName,
                    CustomerPhone = model.CustomerPhone,
                    Status = OrderStatus.Pending,
                    CustomerNote = string.IsNullOrWhiteSpace(model.CustomerNote) ? null : model.CustomerNote.Trim(),
                    CreatedAt = DateTime.UtcNow
                };
            }


            decimal subtotal = 0;


            // =================================================
            // CREATE ORDER ITEMS
            // =================================================

            foreach (var cartItem in cart.Items)
            {
                var currentItem =
                    currentMenuItems
                        .First(m =>
                            m.Id ==
                            cartItem.MenuItemId);


                // ---------------------------------------------
                // SERVING OPTION / NORMAL ITEM
                // ---------------------------------------------
                //
                // If the menu item has serving options
                // such as Half, Full, Single, Double:
                // validate the selected option.
                //
                // If the menu item has NO serving options:
                // allow the item to be ordered directly
                // using MenuItem.Price.
                // ---------------------------------------------

                MenuItemOption? currentOption =
                    null;


                if (currentItem.Options.Any())
                {
                    currentOption =
                        currentItem.Options
                            .FirstOrDefault(o =>
                                o.Id ==
                                    cartItem.OptionId &&
                                o.IsAvailable);


                    if (currentOption == null)
                    {
                        ModelState.AddModelError(
                            string.Empty,
                            $"{currentItem.Name} - {cartItem.OptionName} is no longer available."
                        );


                        model.Cart = cart;


                        return View(
                            "Checkout",
                            model);
                    }
                }


                // ---------------------------------------------
                // DEFENSIVE QUANTITY VALIDATION
                // ---------------------------------------------

                var quantity =
                    Math.Clamp(
                        cartItem.Quantity,
                        1,
                        100
                    );


                // ---------------------------------------------
                // SERVER PRICE
                // ---------------------------------------------
                //
                // With a serving option:
                //     use option price.
                //
                // Without a serving option:
                //     use MenuItem.Price.
                // ---------------------------------------------

                var unitPrice =
                    currentOption != null
                        ? currentOption.Price
                        : currentItem.Price;


                var lineTotal =
                    unitPrice *
                    quantity;


                subtotal +=
                    lineTotal;


                // ---------------------------------------------
                // SAVE ORDER ITEM
                // ---------------------------------------------

                order.Items.Add(
                    new OrderItem
                    {
                        MenuItemId =
                            currentItem.Id,

                        MenuItemOptionId =
                            currentOption?.Id,

                        ItemName =
                            currentItem.Name,

                        OptionName =
                            currentOption?.Name,

                        UnitPrice =
                            unitPrice,

                        Quantity =
                            quantity,

                        LineTotal =
                            lineTotal
                    }
                );
            }


            // =================================================
            // TOTALS
            // =================================================

            // Add the newly selected items to the existing order total.
            order.Subtotal = decimal.Round(order.Subtotal + subtotal, 2);
            // Tax is currently disabled for Qrumble.
            order.Tax = 0;
            order.Total = decimal.Round(order.Subtotal + order.Tax, 2);
            order.UpdatedAt = DateTime.UtcNow;


            // =================================================
            // SAVE ORDER
            // =================================================

            if (!isAdditionalOrder)
            {
                _context.Orders.Add(order);
            }

            await _context.SaveChangesAsync();


            // =================================================
            // SAVE CURRENT ORDER FOR CUSTOMER
            // =================================================

            HttpContext.Session.SetInt32(
                "RestaurantQR_CurrentOrderId",
                order.Id
            );


            // =================================================
            // NOTIFY KITCHEN / RESTAURANT ADMIN
            // =================================================

            if (isAdditionalOrder)
            {
                var addedItems = order.Items
                    .TakeLast(cart.Items.Count)
                    .Select(i => new
                    {
                        name = i.ItemName,
                        optionName = i.OptionName,
                        quantity = i.Quantity
                    })
                    .ToList();

                var itemsUpdate = new
                {
                    orderId = order.Id,
                    orderNumber = order.OrderNumber,
                    tableNumber = cart.TableNumber,
                    subtotal = order.Subtotal,
                    tax = order.Tax,
                    total = order.Total,
                    addedItems,
                    itemCount = addedItems.Sum(i => i.quantity)
                };

                // Customer tracking receives the total update.
                await _orderHub.Clients.Group(OrderHub.GetOrderGroup(order.TrackingToken))
                    .SendAsync("OrderItemsChanged", itemsUpdate);

                // Admin and kitchen receive one explicit customer-added-items alert.
                await _orderHub.Clients.Group(OrderHub.GetRestaurantGroup(order.RestaurantId))
                    .SendAsync("CustomerAddedItems", itemsUpdate);
            }
            else
            {
                await _orderHub.Clients.Group(OrderHub.GetRestaurantGroup(order.RestaurantId))
                    .SendAsync("NewOrder", new { orderId = order.Id, orderNumber = order.OrderNumber });
            }


            // =================================================
            // NOTIFY SUPERADMIN ANALYTICS
            // =================================================
            //
            // A newly created order means RestaurantQR platform
            // usage has changed.
            //
            // The SuperAdmin dashboard receives this event,
            // requests fresh analytics from SQL and updates the
            // Platform Usage graph without refreshing the page.
            // =================================================

            await _orderHub.Clients
                .Group(
                    OrderHub
                        .GetSuperAdminAnalyticsGroup()
                )
                .SendAsync(
                    "PlatformAnalyticsChanged",
                    new
                    {
                        source =
                            "NewOrder",

                        orderId =
                            order.Id,

                        restaurantId =
                            order.RestaurantId,

                        occurredAtUtc =
                            DateTime.UtcNow
                    }
                );


            // =================================================
            // CLEAR CART
            // =================================================

            HttpContext.Session
                .Remove(CartKey);


            return RedirectToAction(nameof(Confirmation), new { id = order.Id });
        }


        // =====================================================
        // CONFIRMATION
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Confirmation(
            int id)
        {
            var sessionId =
                HttpContext.Session.Id;


            var order =
                await _context.Orders
                    .Include(o => o.Restaurant)
                    .Include(o =>
                        o.RestaurantTable)
                    .FirstOrDefaultAsync(o =>
                        o.Id == id &&
                        o.CustomerSessionId ==
                            sessionId);


            if (order == null)
            {
                return NotFound();
            }


            var model =
                new OrderConfirmationViewModel
                {
                    OrderId =
                        order.Id,

                    OrderNumber =
                        order.OrderNumber,

                    TableNumber =
                        order.RestaurantTable
                            .TableNumber,

                    Total =
                        order.Total,

                    Status =
                        order.Status
                            .ToString(),

                    TrackingToken =
                        order.TrackingToken,

                    GoogleReviewEnabled =
                        order.Restaurant.GoogleReviewEnabled &&
                        !string.IsNullOrWhiteSpace(order.Restaurant.GoogleReviewUrl),

                    GoogleReviewUrl =
                        order.Restaurant.GoogleReviewUrl
                };

            ViewBag.QRToken = order.RestaurantTable.QRToken;


            return View(model);
        }


        private static string? NormalizeCustomerPhone(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var trimmed = value.Trim();
            var hasLeadingPlus = trimmed.StartsWith('+');
            var digits = new string(trimmed.Where(char.IsDigit).ToArray());

            if (digits.Length < 7 || digits.Length > 15)
                return null;

            return hasLeadingPlus ? $"+{digits}" : digits;
        }


        // =====================================================
        // ORDER NUMBER
        // =====================================================

        private static string GenerateOrderNumber()
        {
            return
                $"ORD-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(1000, 9999)}";
        }


        // =====================================================
        // TRACK CURRENT ORDER
        // =====================================================

        [HttpGet]
        public async Task<IActionResult>
            TrackCurrentOrder()
        {
            var orderId =
                HttpContext.Session.GetInt32(
                    "RestaurantQR_CurrentOrderId"
                );


            if (!orderId.HasValue)
            {
                return RedirectToAction(
                    "Index",
                    "Home");
            }


            var sessionId =
                HttpContext.Session.Id;


            var order =
                await _context.Orders
                    .Include(o => o.Restaurant)
                    .Include(o =>
                        o.RestaurantTable)
                    .FirstOrDefaultAsync(o =>
                        o.Id ==
                            orderId.Value &&
                        o.CustomerSessionId ==
                            sessionId);


            if (order == null)
            {
                HttpContext.Session.Remove(
                    "RestaurantQR_CurrentOrderId"
                );


                return RedirectToAction(
                    "Index",
                    "Home");
            }


            var model =
                new OrderConfirmationViewModel
                {
                    OrderId =
                        order.Id,

                    OrderNumber =
                        order.OrderNumber,

                    TableNumber =
                        order.RestaurantTable
                            .TableNumber,

                    Total =
                        order.Total,

                    Status =
                        order.Status
                            .ToString(),

                    TrackingToken =
                        order.TrackingToken,

                    GoogleReviewEnabled =
                        order.Restaurant.GoogleReviewEnabled &&
                        !string.IsNullOrWhiteSpace(order.Restaurant.GoogleReviewUrl),

                    GoogleReviewUrl =
                        order.Restaurant.GoogleReviewUrl
                };


            return View(
                "Confirmation",
                model);
        }

        // ================= CUSTOMER INVOICE =================

        [HttpGet]
        public async Task<IActionResult> Invoice(int id)
        {
            var sessionId = HttpContext.Session.Id;

            var order = await _context.Orders
                .Include(o => o.Restaurant)
                .Include(o => o.RestaurantTable)
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o =>
                    o.Id == id &&
                    o.CustomerSessionId == sessionId);

            if (order == null)
            {
                return NotFound();
            }

            // Invoice sirf completed order ke liye
            if (order.Status != OrderStatus.Completed)
            {
                return BadRequest();
            }

            return PartialView("_Invoice", order);
        }


        [HttpGet]
        public async Task<IActionResult> MyOrders()
        {
            var sessionId = HttpContext.Session.Id;

            var orders = await _context.Orders
                .Include(o => o.RestaurantTable)
                .Include(o => o.Items)
                .Where(o => o.CustomerSessionId == sessionId)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();

            return View(orders);
        }

        [HttpGet]
        public async Task<IActionResult> InvoicePage(int id)
        {
            var sessionId = HttpContext.Session.Id;

            var order = await _context.Orders
                .Include(o => o.Restaurant)
                .Include(o => o.RestaurantTable)
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o =>
                    o.Id == id &&
                    o.CustomerSessionId == sessionId);

            if (order == null)
            {
                return NotFound();
            }

            if (order.Status != OrderStatus.Completed)
            {
                return BadRequest("Invoice is available only after the order is completed.");
            }

            return View("Invoice", order);
        }

    }
}