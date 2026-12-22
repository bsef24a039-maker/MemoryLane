
using MemoryLane_D2_MVC.Data;
using MemoryLane_D2_MVC.Models;
using MemoryLane_D2_MVC.Interfaces;
using MemoryLane_D2_MVC.Repositories;
using MemoryLane_D2_MVC.Hubs;
using MemoryLane_D2_MVC.Middleware;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// MVC
builder.Services.AddControllersWithViews();

// In-Memory Cache
builder.Services.AddMemoryCache();

// Database Connection
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")));

// Dapper Connection Factory
builder.Services.AddSingleton<IDbConnectionFactory, SqlConnectionFactory>();

// Repository Dependency Injection
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IMemoryRepository, MemoryRepository>();
builder.Services.AddScoped<IAlbumRepository, AlbumRepository>();

// Generic Repository
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));

// Session Configuration
builder.Services.AddDistributedMemoryCache();

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(20);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// SignalR Configuration
builder.Services.AddSignalR();

// Identity Configuration
builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
{
    options.SignIn.RequireConfirmedAccount = false;

    options.Password.RequiredLength = 6;
    options.Password.RequireDigit = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<ApplicationDbContext>();

// Authorization Policies
builder.Services.AddAuthorization(options =>
{
    // Role-based authorization
    options.AddPolicy("AdminOnly", policy =>
        policy.RequireAuthenticatedUser()
              .RequireRole("Admin"));

    // Claims-based authorization
    options.AddPolicy("ManageUsers", policy =>
        policy.RequireAuthenticatedUser()
              .RequireClaim("Permission", "ManageUsers"));

    // Admin role AND admin permission claim
    options.AddPolicy("AdminManagement", policy =>
        policy.RequireAuthenticatedUser()
              .RequireRole("Admin")
              .RequireClaim("Permission", "ManageUsers"));

    // Users and admins can access their memory area
    options.AddPolicy("MemoryAccess", policy =>
        policy.RequireAuthenticatedUser()
              .RequireRole("User", "Admin"));
});

var app = builder.Build();

// Initialize Roles, Admin and Claims
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;

    await DbInitializer.SeedRolesAndAdminAsync(services);
}

// Middleware
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseStaticFiles();

// Custom Request Logging Middleware
app.UseMiddleware<RequestLoggingMiddleware>();

app.UseRouting();

app.UseSession();

app.UseAuthentication();
app.UseAuthorization();

// SignalR Hub Route
app.MapHub<NotificationHub>("/notificationHub");

// Routing
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapRazorPages();

app.Run();
