using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using RestaurantQR.Models;

namespace RestaurantQR.Data
{
    public class ApplicationDbContext
        : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }


        // =========================================================
        // DB SETS
        // =========================================================

        public DbSet<Restaurant> Restaurants
            => Set<Restaurant>();

        public DbSet<RestaurantTable> RestaurantTables
            => Set<RestaurantTable>();

        public DbSet<Category> Categories
            => Set<Category>();

        public DbSet<MenuItem> MenuItems
            => Set<MenuItem>();

        public DbSet<MenuItemOption> MenuItemOptions
            => Set<MenuItemOption>();

        public DbSet<Order> Orders
            => Set<Order>();

        public DbSet<OrderItem> OrderItems
            => Set<OrderItem>();

        public DbSet<SubscriptionPlan> SubscriptionPlans
            => Set<SubscriptionPlan>();

        public DbSet<Subscription> Subscriptions
            => Set<Subscription>();

        public DbSet<PlatformPaymentSetting> PlatformPaymentSettings
            => Set<PlatformPaymentSetting>();


        // =========================================================
        // SUBSCRIPTION REMINDER LOGS
        // =========================================================

        public DbSet<SubscriptionReminderLog>
            SubscriptionReminderLogs
            => Set<SubscriptionReminderLog>();


        protected override void OnModelCreating(
            ModelBuilder builder)
        {
            base.OnModelCreating(builder);


            // =====================================================
            // TDA TABLE NAMES
            // =====================================================

            builder.Entity<Restaurant>()
                .ToTable("QRU_Restaurants");

            builder.Entity<RestaurantTable>()
                .ToTable("QRU_RestaurantTables");

            builder.Entity<Category>()
                .ToTable("QRU_Categories");

            builder.Entity<MenuItem>()
                .ToTable("QRU_MenuItems");

            builder.Entity<MenuItemOption>()
                .ToTable("QRU_MenuItemOptions");

            builder.Entity<Order>()
                .ToTable("QRU_Orders");

            builder.Entity<OrderItem>()
                .ToTable("QRU_OrderItems");

            builder.Entity<SubscriptionPlan>()
                .ToTable("QRU_SubscriptionPlans");

            builder.Entity<Subscription>()
                .ToTable("QRU_Subscriptions");

            builder.Entity<PlatformPaymentSetting>()
                .ToTable("QRU_PlatformPaymentSettings");


            // NEW
            builder.Entity<SubscriptionReminderLog>()
                .ToTable("QRU_SubscriptionReminderLogs");


            // =====================================================
            // ASP.NET IDENTITY TABLE NAMES
            // =====================================================

            builder.Entity<ApplicationUser>()
                .ToTable("QRU_AspNetUsers");

            builder.Entity<IdentityRole>()
                .ToTable("QRU_AspNetRoles");

            builder.Entity<IdentityRoleClaim<string>>()
                .ToTable("QRU_AspNetRoleClaims");

            builder.Entity<IdentityUserClaim<string>>()
                .ToTable("QRU_AspNetUserClaims");

            builder.Entity<IdentityUserLogin<string>>()
                .ToTable("QRU_AspNetUserLogins");

            builder.Entity<IdentityUserRole<string>>()
                .ToTable("QRU_AspNetUserRoles");

            builder.Entity<IdentityUserToken<string>>()
                .ToTable("QRU_AspNetUserTokens");


            // =====================================================
            // ORDER RELATIONSHIPS
            // =====================================================

            builder.Entity<Order>()
                .HasOne(o => o.Restaurant)
                .WithMany()
                .HasForeignKey(o => o.RestaurantId)
                .OnDelete(DeleteBehavior.Restrict);


            builder.Entity<Order>()
                .HasOne(o => o.RestaurantTable)
                .WithMany()
                .HasForeignKey(o => o.RestaurantTableId)
                .OnDelete(DeleteBehavior.Restrict);


            builder.Entity<OrderItem>()
                .HasOne(oi => oi.MenuItem)
                .WithMany()
                .HasForeignKey(oi => oi.MenuItemId)
                .OnDelete(DeleteBehavior.Restrict);


            // =====================================================
            // ORDER ITEM -> MENU ITEM OPTION
            // =====================================================

            builder.Entity<OrderItem>()
                .HasOne(oi => oi.MenuItemOption)
                .WithMany()
                .HasForeignKey(oi => oi.MenuItemOptionId)
                .OnDelete(DeleteBehavior.Restrict);


            // =====================================================
            // ORDER -> ORDER ITEMS
            // =====================================================

            builder.Entity<OrderItem>()
                .HasOne(oi => oi.Order)
                .WithMany(o => o.Items)
                .HasForeignKey(oi => oi.OrderId)
                .OnDelete(DeleteBehavior.Cascade);


            // =====================================================
            // SUBSCRIPTION RELATIONSHIPS
            // =====================================================

            builder.Entity<Subscription>()
                .HasOne(s => s.Restaurant)
                .WithMany(r => r.Subscriptions)
                .HasForeignKey(s => s.RestaurantId)
                .OnDelete(DeleteBehavior.Restrict);


            builder.Entity<Subscription>()
                .HasOne(s => s.SubscriptionPlan)
                .WithMany(p => p.Subscriptions)
                .HasForeignKey(s => s.SubscriptionPlanId)
                .OnDelete(DeleteBehavior.Restrict);


            // =====================================================
            // SUBSCRIPTION REMINDER LOG RELATIONSHIP
            // =====================================================
            //
            // One Subscription can have:
            //
            // 7-day reminder
            // 6-day reminder
            // ...
            // 1-day reminder
            // expired notification
            //
            // If subscription is deleted, its reminder history
            // can safely be deleted as well.
            // =====================================================

            builder.Entity<SubscriptionReminderLog>()
                .HasOne(r => r.Subscription)
                .WithMany()
                .HasForeignKey(r => r.SubscriptionId)
                .OnDelete(DeleteBehavior.Cascade);


            // =====================================================
            // DUPLICATE EMAIL PROTECTION
            // =====================================================
            //
            // Prevents sending the exact same reminder twice.
            //
            // Example:
            //
            // SubscriptionId = 10
            // DaysRemaining = 7
            // ReminderType = ExpiryReminder
            //
            // This combination can exist only once.
            // =====================================================

            builder.Entity<SubscriptionReminderLog>()
                .HasIndex(r => new
                {
                    r.SubscriptionId,
                    r.DaysRemaining,
                    r.ReminderType
                })
                .IsUnique();


            // =====================================================
            // SUBSCRIPTION MONEY CONFIGURATION
            // =====================================================

            builder.Entity<SubscriptionPlan>()
                .Property(p => p.Price)
                .HasColumnType("decimal(18,2)");


            builder.Entity<Subscription>()
                .Property(s => s.Amount)
                .HasColumnType("decimal(18,2)");


            // =====================================================
            // DEFAULT SUBSCRIPTION PLANS
            // =====================================================

            builder.Entity<SubscriptionPlan>()
                .HasData(
                    new SubscriptionPlan
                    {
                        Id = 1,
                        Name = "6 Months",
                        DurationDays = 180,
                        Price = 9999m,
                        IsActive = true,
                        IsCustom = false,
                        CreatedAt =
                            new DateTime(2026, 1, 1)
                    },

                    new SubscriptionPlan
                    {
                        Id = 2,
                        Name = "1 Year",
                        DurationDays = 365,
                        Price = 17999m,
                        IsActive = true,
                        IsCustom = false,
                        CreatedAt =
                            new DateTime(2026, 1, 1)
                    }
                );


            // =====================================================
            // MENU ITEM -> MENU ITEM OPTIONS
            // =====================================================

            builder.Entity<MenuItemOption>()
                .HasOne(o => o.MenuItem)
                .WithMany(m => m.Options)
                .HasForeignKey(o => o.MenuItemId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}