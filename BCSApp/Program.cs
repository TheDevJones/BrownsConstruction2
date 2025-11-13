using BCSApp.Data;
using BCSApp.Models;
using BCSApp.Services;
using BCSApp.Services.FirestoreService;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Serilog;
using System.Linq;

var builder = WebApplication.CreateBuilder(args);

// Configure Serilog
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("logs/log-.txt", rollingInterval: RollingInterval.Day)
    .CreateLogger();

builder.Host.UseSerilog();

// Add services to the container.
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Register Firestore Services
var firestoreProjectId = builder.Configuration["Firestore:ProjectId"] ?? "browns-construction-service";
var firestoreJsonPath = builder.Configuration["Firestore:JsonPath"];

// If path is not configured or doesn't exist, try relative path
if (string.IsNullOrEmpty(firestoreJsonPath) || !System.IO.File.Exists(firestoreJsonPath))
{
    var relativePath = Path.Combine(Directory.GetCurrentDirectory(), "Firebase(key)", "browns-construction-service-firebase-adminsdk-fbsvc-b575c0fbeb.json.json");
    if (System.IO.File.Exists(relativePath))
    {
        firestoreJsonPath = relativePath;
    }
    else
    {
        // Fallback to configured path or default
        firestoreJsonPath = builder.Configuration["Firestore:JsonPath"] ?? 
            Path.Combine(Directory.GetCurrentDirectory(), "Firebase(key)", "browns-construction-service-firebase-adminsdk-fbsvc-b575c0fbeb.json.json");
    }
}

builder.Services.AddSingleton<FirestoreServices>(sp => 
    new FirestoreServices(firestoreProjectId, firestoreJsonPath));

builder.Services.AddScoped<IFirestoreSyncService, FirestoreSyncService>();



builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options => 
{
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = true;
    options.Password.RequiredLength = 6;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.AddControllersWithViews()
    .AddNewtonsoftJson();

builder.Services.AddRazorPages();

// Enable in-memory cache and session
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// Add file upload services
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 104857600; // 100MB
});

builder.Services.AddHttpClient<IDeepSeekService, DeepSeekService>(client =>
{
    client.Timeout = TimeSpan.FromMinutes(2);
    client.DefaultRequestHeaders.Add("User-Agent", "BCSApp/1.0");
});
builder.Services.AddScoped<IDeepSeekService, DeepSeekService>();



var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.UseSession();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapRazorPages();

// Seed the database
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        
        // Only seed if no users exist
        if (!context.Users.Any())
        {
            await SeedData.Initialize(context, userManager, roleManager);
            Log.Information("Database seeded successfully");
        }
        else
        {
            Log.Information("Database already contains users, skipping seeding");
        }
    }
    catch (Exception ex)
    {
        Log.Error(ex, "An error occurred seeding the database");
        // Don't fail the application startup if seeding fails
    }
}

app.Run();
