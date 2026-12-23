
using MemoryLane_D2_MVC.Data;
using MemoryLane_D2_MVC.Models;
using MemoryLane_D2_MVC.Interfaces;
using MemoryLane_D2_MVC.Repositories;
using MemoryLane_D2_MVC.Hubs;
using MemoryLane_D2_MVC.Middleware;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

using Azure.Identity;
using Azure.Storage.Blobs;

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

// Azure Blob Storage Configuration
BlobServiceClient blobServiceClient;

if (builder.Environment.IsDevelopment())
{
    // Local development: use connection string from User Secrets
    var connectionString = builder.Configuration[
        "AzureStorage:ConnectionString"];

    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException(
            "Azure Storage connection string is missing from User Secrets.");
    }

    blobServiceClient = new BlobServiceClient(connectionString);
}
else
{
    // Azure App Service: use Managed Identity
    blobServiceClient = new BlobServiceClient(
        new Uri("https://memorylanestorage.blob.core.windows.net"),
        new ManagedIdentityCredential());
}

builder.Services.AddSingleton(blobServiceClient);

// Azure Blob Container
builder.Services.AddSingleton(sp =>
    sp.GetRequiredService<BlobServiceClient>()
      .GetBlobContainerClient("memorylane-photos"));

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
    options.AddPolicy("AdminOnly", policy =>
        policy.RequireAuthenticatedUser().RequireRole("Admin"));

    options.AddPolicy("ManageUsers", policy =>
        policy.RequireAuthenticatedUser()
              .RequireClaim("Permission", "ManageUsers"));

    options.AddPolicy("AdminManagement", policy =>
        policy.RequireAuthenticatedUser()
              .RequireRole("Admin")
              .RequireClaim("Permission", "ManageUsers"));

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

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseMiddleware<RequestLoggingMiddleware>();

app.UseRouting();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

// Azure Blob Storage Image Endpoint
app.MapGet("/uploads/{fileName}", async (
    string fileName,
    BlobContainerClient container) =>
{
    var safeFileName = Path.GetFileName(fileName);

    if (string.IsNullOrWhiteSpace(safeFileName) ||
        safeFileName != fileName)
    {
        return Results.BadRequest();
    }

    var blobClient = container.GetBlobClient(safeFileName);

    var exists = await blobClient.ExistsAsync();

    if (!exists.Value)
    {
        return Results.NotFound();
    }

    var download = await blobClient.DownloadStreamingAsync();

    return Results.Stream(
        download.Value.Content,
        download.Value.Details.ContentType
            ?? "application/octet-stream");
});

// SignalR Hub
app.MapHub<NotificationHub>("/notificationHub");

// MVC Default Route
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// Identity Razor Pages
app.MapRazorPages();

app.Run();
