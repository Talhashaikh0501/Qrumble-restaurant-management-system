using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using RestaurantQR.Data;
using RestaurantQR.Hubs;
using RestaurantQR.Models;
using RestaurantQR.ViewModels;

namespace RestaurantQR.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "RestaurantAdmin")]
    public class OrderController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IHubContext<OrderHub> _orderHub;

        public OrderController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, IHubContext<OrderHub> orderHub)
        {
            _context = context;
            _userManager = userManager;
            _orderHub = orderHub;
        }

        private async Task<int?> GetRestaurantIdAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            return user?.RestaurantId;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? status)
        {
            var restaurantId = await GetRestaurantIdAsync();
            if (restaurantId == null) return Forbid();

            var query = _context.Orders.AsNoTracking().Where(o => o.RestaurantId == restaurantId);
            if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<OrderStatus>(status, true, out var parsedStatus))
                query = query.Where(o => o.Status == parsedStatus);

            var orders = await query.OrderByDescending(o => o.CreatedAt)
                .Select(o => new AdminOrderViewModel
                {
                    Id = o.Id,
                    OrderNumber = o.OrderNumber,
                    TableNumber = o.RestaurantTable.TableNumber,
                    Status = o.Status.ToString(),
                    Total = o.Total,
                    CreatedAt = o.CreatedAt,
                    ItemCount = o.Items.Sum(i => i.Quantity)
                }).ToListAsync();

            ViewBag.CurrentStatus = status;
            return View("~/Areas/Admin/Views/Order/Index.cshtml", orders);
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var restaurantId = await GetRestaurantIdAsync();
            if (restaurantId == null) return Forbid();

            var order = await _context.Orders.AsNoTracking()
                .Where(o => o.Id == id && o.RestaurantId == restaurantId)
                .Select(o => new AdminOrderDetailsViewModel
                {
                    Id = o.Id,
                    CustomerName = o.CustomerName,
                    CustomerPhone = o.CustomerPhone,
                    OrderNumber = o.OrderNumber,
                    TableNumber = o.RestaurantTable.TableNumber,
                    Status = o.Status.ToString(),
                    Subtotal = o.Subtotal,
                    Tax = o.Tax,
                    Total = o.Total,
                    CustomerNote = o.CustomerNote,
                    CreatedAt = o.CreatedAt,
                    UpdatedAt = o.UpdatedAt,
                    Items = o.Items.Select(i => new AdminOrderItemViewModel
                    {
                        Name = i.ItemName,
                        UnitPrice = i.UnitPrice,
                        Quantity = i.Quantity,
                        LineTotal = i.LineTotal,
                        AddedByAdmin = i.AddedByAdmin
                    }).ToList()
                }).FirstOrDefaultAsync();

            if (order == null) return NotFound();

            ViewBag.MenuItems = await _context.MenuItems
                .Include(m => m.Category)
                .Where(m => m.Category.RestaurantId == restaurantId && m.IsAvailable && m.Category.IsActive)
                .OrderBy(m => m.Name)
                .ToListAsync();

            ViewBag.MenuOptions = await _context.MenuItemOptions
                .Include(o => o.MenuItem)
                .ThenInclude(m => m.Category)
                .Where(o => o.MenuItem.Category.RestaurantId == restaurantId && o.IsAvailable && o.MenuItem.IsAvailable)
                .OrderBy(o => o.MenuItem.Name).ThenBy(o => o.DisplayOrder)
                .ToListAsync();

            return View("~/Areas/Admin/Views/Order/Details.cshtml", order);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AcceptOrder(int id)
        {
            var restaurantId = await GetRestaurantIdAsync();
            if (restaurantId == null) return Forbid();

            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == id && o.RestaurantId == restaurantId);
            if (order == null) return NotFound();
            if (order.Status != OrderStatus.Pending)
            {
                TempData["Error"] = "Only pending orders can be accepted.";
                return RedirectToAction(nameof(Details), new { id });
            }

            order.Status = OrderStatus.Accepted;
            order.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            var statusUpdate = new { orderId = order.Id, status = order.Status.ToString() };
            await _orderHub.Clients.Group(OrderHub.GetOrderGroup(order.TrackingToken))
                .SendAsync("OrderStatusChanged", statusUpdate);
            await _orderHub.Clients.Group(OrderHub.GetRestaurantGroup(order.RestaurantId))
                .SendAsync("OrderStatusChanged", statusUpdate);

            TempData["Success"] = "Order accepted and sent to the kitchen.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CompleteOrder(int id)
        {
            var restaurantId = await GetRestaurantIdAsync();
            if (restaurantId == null) return Forbid();

            var order = await _context.Orders
                .FirstOrDefaultAsync(o => o.Id == id && o.RestaurantId == restaurantId);

            if (order == null) return NotFound();

            // An admin can complete an order once it has been accepted.
            // Pending orders must first pass through the acceptance step.
            if (order.Status != OrderStatus.Accepted &&
                order.Status != OrderStatus.Preparing &&
                order.Status != OrderStatus.Ready)
            {
                TempData["Error"] = "Only accepted orders that are still in progress can be marked as completed.";
                return RedirectToAction(nameof(Details), new { id });
            }

            order.Status = OrderStatus.Completed;
            order.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            var statusUpdate = new
            {
                orderId = order.Id,
                status = order.Status.ToString()
            };

            await _orderHub.Clients
                .Group(OrderHub.GetOrderGroup(order.TrackingToken))
                .SendAsync("OrderStatusChanged", statusUpdate);

            await _orderHub.Clients
                .Group(OrderHub.GetRestaurantGroup(order.RestaurantId))
                .SendAsync("OrderStatusChanged", statusUpdate);

            TempData["Success"] = "Order marked as completed.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectOrder(int id)
        {
            var restaurantId = await GetRestaurantIdAsync();
            if (restaurantId == null) return Forbid();

            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == id && o.RestaurantId == restaurantId);
            if (order == null) return NotFound();
            if (order.Status != OrderStatus.Pending)
            {
                TempData["Error"] = "Only pending orders can be rejected.";
                return RedirectToAction(nameof(Details), new { id });
            }

            order.Status = OrderStatus.Cancelled;
            order.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            var statusUpdate = new { orderId = order.Id, status = order.Status.ToString() };
            await _orderHub.Clients.Group(OrderHub.GetOrderGroup(order.TrackingToken))
                .SendAsync("OrderStatusChanged", statusUpdate);
            await _orderHub.Clients.Group(OrderHub.GetRestaurantGroup(order.RestaurantId))
                .SendAsync("OrderStatusChanged", statusUpdate);

            TempData["Success"] = "Order rejected.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddItem(int id, int menuItemId, int? menuItemOptionId, int quantity)
        {
            var restaurantId = await GetRestaurantIdAsync();
            if (restaurantId == null) return Forbid();
            if (quantity < 1 || quantity > 50)
            {
                TempData["Error"] = "Quantity must be between 1 and 50.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == id && o.RestaurantId == restaurantId);
            if (order == null) return NotFound();
            if (order.Status == OrderStatus.Completed || order.Status == OrderStatus.Cancelled)
            {
                TempData["Error"] = "Items cannot be added to a completed or cancelled order.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var menuItem = await _context.MenuItems
                .Include(m => m.Category)
                .FirstOrDefaultAsync(m => m.Id == menuItemId &&
                    m.Category.RestaurantId == restaurantId &&
                    m.Category.IsActive && m.IsAvailable);
            if (menuItem == null)
            {
                TempData["Error"] = "The selected menu item is unavailable or does not belong to this restaurant.";
                return RedirectToAction(nameof(Details), new { id });
            }

            MenuItemOption? option = null;
            if (menuItemOptionId.HasValue)
            {
                option = await _context.MenuItemOptions.FirstOrDefaultAsync(o =>
                    o.Id == menuItemOptionId.Value && o.MenuItemId == menuItem.Id && o.IsAvailable);
                if (option == null)
                {
                    TempData["Error"] = "The selected item option is invalid.";
                    return RedirectToAction(nameof(Details), new { id });
                }
            }

            var unitPrice = option?.Price ?? menuItem.Price;
            var itemName = menuItem.Name;
            _context.OrderItems.Add(new OrderItem
            {
                OrderId = order.Id,
                MenuItemId = menuItem.Id,
                MenuItemOptionId = option?.Id,
                ItemName = itemName,
                OptionName = option?.Name,
                UnitPrice = unitPrice,
                Quantity = quantity,
                LineTotal = decimal.Round(unitPrice * quantity, 2),
                AddedByAdmin = true
            });

            var previousSubtotal = order.Subtotal;
            var taxRate = previousSubtotal > 0 ? order.Tax / previousSubtotal : 0m;
            order.Subtotal = decimal.Round(order.Subtotal + (unitPrice * quantity), 2);
            order.Tax = decimal.Round(order.Subtotal * taxRate, 2);
            order.Total = decimal.Round(order.Subtotal + order.Tax, 2);
            order.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            var itemsUpdate = new
            {
                orderId = order.Id,
                subtotal = order.Subtotal,
                tax = order.Tax,
                total = order.Total
            };
            await _orderHub.Clients.Group(OrderHub.GetOrderGroup(order.TrackingToken))
                .SendAsync("OrderItemsChanged", itemsUpdate);
            await _orderHub.Clients.Group(OrderHub.GetRestaurantGroup(order.RestaurantId))
                .SendAsync("OrderItemsChanged", itemsUpdate);

            TempData["Success"] = $"{quantity} × {itemName} added to the order. Total updated.";
            return RedirectToAction(nameof(Details), new { id });
        }
    }
}