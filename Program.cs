using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using RestaurantQR.Security;
using RestaurantQR.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RestaurantQR.Data;
using RestaurantQR.Hubs;
using RestaurantQR.Models;

var builder = WebApplication.CreateBuilder(args);

// -------------------------------------------------
// Canonical public URL and reverse-proxy configuration
// -------------------------------------------------

var publicBaseUrl = builder.Configuration["PublicBaseUrl"];
Uri? publicBaseUri = null;

if (!string.IsNullOrWhiteSpace(publicBaseUrl))
{
    if (!Uri.TryCreate(publicBaseUrl.Trim(), UriKind.Absolute, out publicBaseUri) ||
        publicBaseUri.Scheme != Uri.UriSchemeHttps ||
        !string.IsNullOrEmpty(publicBaseUri.UserInfo) ||
        !string.IsNullOrEmpty(publicBaseUri.Query) ||
        !string.IsNullOrEmpty(publicBaseUri.Fragment) ||
        publicBaseUri.AbsolutePath != "/")
    {
        throw new InvalidOperationException(
            "PublicBaseUrl must be a valid HTTPS origin, for example https://your-domain.com.");
    }
}
else if (!builder.Environment.IsDevelopment())
{
    throw new InvalidOperationException(
        "PublicBaseUrl must be configured with your HTTPS domain before running Qrumble outside Development.");
}

var knownProxyAddresses =
    builder.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>()
    ?? Array.Empty<string>();

var parsedKnownProxies = new List<IPAddress>();

foreach (var proxyAddress in knownProxyAddresses)
{
    if (!IPAddress.TryParse(proxyAddress, out var parsedAddress))
    {
        throw new InvalidOperationException(
            $"ForwardedHeaders:KnownProxies contains an invalid IP address: '{proxyAddress}'.");
    }

    parsedKnownProxies.Add(parsedAddress);
}

if (parsedKnownProxies.Count > 0)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders =
            ForwardedHeaders.XForwardedFor |
            ForwardedHeaders.XForwardedProto |
            ForwardedHeaders.XForwardedHost;

        options.ForwardLimit = 1;

        foreach (var proxyAddress in parsedKnownProxies)
        {
            options.KnownProxies.Add(proxyAddress);
        }

        if (publicBaseUri != null)
        {
            options.AllowedHosts.Add(publicBaseUri.Host);
        }
    });
}

// -------------------------------------------------
// Database
// -------------------------------------------------

var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Connection string 'DefaultConnection' was not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        connectionString,
        sqlOptions =>
        {
            sqlOptions.MigrationsHistoryTable("TDA_EFMigrationsHistory");
        }));


// -------------------------------------------------
// Identity
// -------------------------------------------------

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;

        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequiredLength = 6;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();


builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
});


// -------------------------------------------------
// MVC
// -------------------------------------------------

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<ActiveRestaurantFilter>();
});


// -------------------------------------------------
// SignalR
// -------------------------------------------------

builder.Services.AddSignalR();


// -------------------------------------------------
// Application Services
// -------------------------------------------------

builder.Services.AddScoped<QRCodeService>();


// -------------------------------------------------
// EMAIL SERVICE
// -------------------------------------------------

builder.Services.AddScoped<IEmailService, EmailService>();


// -------------------------------------------------
// AUTOMATIC SUBSCRIPTION REMINDER SERVICE
// -------------------------------------------------
//
// Checks subscriptions every hour.
//
// Sends:
// 7 day reminder
// 6 day reminder
// 5 day reminder
// 4 day reminder
// 3 day reminder
// 2 day reminder
// 1 day reminder
//
// After expiry:
// Subscription -> Expired
// Restaurant -> Inactive
// Final expired email
// -------------------------------------------------

builder.Services.AddHostedService<SubscriptionReminderService>();


// -------------------------------------------------
// Session
// -------------------------------------------------

builder.Services.AddDistributedMemoryCache();

builder.Services.AddSession(options =>
{
    options.IdleTimeout =
        TimeSpan.FromMinutes(60);

    options.Cookie.HttpOnly =
        true;

    options.Cookie.IsEssential =
        true;
});


// -------------------------------------------------
// Server URL
// -------------------------------------------------

builder.WebHost.UseUrls(
    "http://0.0.0.0:5088"
);

var app = builder.Build();


// -------------------------------------------------
// HTTP Pipeline
// -------------------------------------------------

// Forwarded headers must run before HTTPS redirection, HSTS,
// authentication, and anything else that reads the request scheme/host.
// Only explicitly configured proxy IP addresses are trusted.
if (parsedKnownProxies.Count > 0)
{
    app.UseForwardedHeaders();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(
        "/Home/Error"
    );

    app.UseHsts();
}


if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}


app.UseStaticFiles();

app.UseRouting();

app.UseSession();

app.UseAuthentication();

app.UseAuthorization();


// -------------------------------------------------
// Area Routing
// -------------------------------------------------

app.MapControllerRoute(
    name: "areas",
    pattern:
        "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");


// -------------------------------------------------
// Default Routing
// -------------------------------------------------

app.MapControllerRoute(
    name: "default",
    pattern:
        "{controller=Home}/{action=Index}/{id?}");


// -------------------------------------------------
// SignalR
// -------------------------------------------------

app.MapHub<OrderHub>(
    "/orderHub"
);


// -------------------------------------------------
// Seed Roles + SuperAdmin
// -------------------------------------------------

using (var scope =
    app.Services.CreateScope())
{
    await SeedData.InitializeAsync(
        scope.ServiceProvider
    );
}


// -------------------------------------------------

app.Run();