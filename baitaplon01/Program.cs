using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using baitaplon01.Data;
using baitaplon01.Models;
using baitaplon01.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") 
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    // Password settings
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 6;

    // User settings
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedEmail = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

builder.Services.AddControllersWithViews();

// Add PayOS Service
builder.Services.AddHttpClient<PayOSService>();
builder.Services.AddScoped<PayOSService>();

// Add Book Image Service
builder.Services.AddHttpClient<BookImageService>();
builder.Services.AddScoped<BookImageService>();

// Add logging
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=AdminHome}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// Initialize database
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        var logger = services.GetRequiredService<ILogger<Program>>();
        
        // Check if database can connect
        var canConnect = await context.Database.CanConnectAsync();
        logger.LogInformation($"Database can connect: {canConnect}");
        
        // Check if database exists and has tables
        var pendingMigrations = await context.Database.GetPendingMigrationsAsync();
        var appliedMigrations = await context.Database.GetAppliedMigrationsAsync();
        
        logger.LogInformation($"Applied migrations: {appliedMigrations.Count()}, Pending migrations: {pendingMigrations.Count()}");
        
        // Check if Identity tables exist by trying to query AspNetRoles
        bool identityTablesExist = false;
        if (canConnect)
        {
            try
            {
                await context.Database.ExecuteSqlRawAsync("SELECT TOP 1 1 FROM AspNetRoles");
                identityTablesExist = true;
                logger.LogInformation("Identity tables already exist.");
            }
            catch
            {
                identityTablesExist = false;
                logger.LogWarning("Identity tables do not exist. Migration needed.");
            }
        }
        
        // Apply migrations if there are pending ones OR if Identity tables don't exist
        if (pendingMigrations.Any() || !identityTablesExist)
        {
            logger.LogInformation("Applying database migrations...");
            try
            {
                await context.Database.MigrateAsync();
                logger.LogInformation("Database migrations applied successfully.");
                
                // Re-check Identity tables after migration
                try
                {
                    await context.Database.ExecuteSqlRawAsync("SELECT TOP 1 1 FROM AspNetRoles");
                    identityTablesExist = true;
                    logger.LogInformation("Identity tables verified after migration.");
                }
                catch
                {
                    logger.LogError("Identity tables still do not exist after migration. Database may need to be reset.");
                    throw new InvalidOperationException("Migration completed but Identity tables are missing. Please drop and recreate the database.");
                }
            }
            catch (Microsoft.Data.SqlClient.SqlException sqlEx) when (sqlEx.Message.Contains("already an object named"))
            {
                // If some tables exist but migration history is missing, we need to drop and recreate
                logger.LogError(sqlEx, "Database is in inconsistent state. Some tables exist but migration failed.");
                logger.LogError("Please run: dotnet ef database drop --force && dotnet ef database update");
                throw new InvalidOperationException("Database migration conflict. Please drop and recreate the database.", sqlEx);
            }
        }
        else
        {
            logger.LogInformation("Database is up to date. No migrations to apply.");
        }
        
        // Seed data only if Identity tables exist
        if (identityTablesExist)
        {
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
            await DbInitializer.InitializeAsync(context, userManager, roleManager);
            logger.LogInformation("Database seeded successfully.");
        }
        else
        {
            logger.LogWarning("Skipping seed data - Identity tables do not exist.");
        }
    }
    catch (Microsoft.Data.SqlClient.SqlException sqlEx)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(sqlEx, "SQL error occurred while initializing the database.");
        
        // If it's a "table already exists" error, try to handle it
        if (sqlEx.Message.Contains("already an object named") && app.Environment.IsDevelopment())
        {
            logger.LogWarning("Database tables already exist. Attempting to continue...");
            // Try to seed data anyway
            try
            {
                var context = services.GetRequiredService<ApplicationDbContext>();
                var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
                var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
                await DbInitializer.InitializeAsync(context, userManager, roleManager);
                logger.LogInformation("Database seeded successfully despite migration conflict.");
            }
            catch (Exception seedEx)
            {
                logger.LogError(seedEx, "Failed to seed database.");
                throw;
            }
        }
        else if (app.Environment.IsDevelopment())
        {
            throw; // Re-throw in development to see the error
        }
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred while initializing the database.");
        // In development, we might want to see the error
        if (app.Environment.IsDevelopment())
        {
            throw; // Re-throw in development to see the error
        }
    }
}

app.Run();
