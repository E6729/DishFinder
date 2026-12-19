using DishFinder.Models;
using Microsoft.EntityFrameworkCore;
using DishFinder.Data;
using DishFinder.Services;
using Microsoft.AspNetCore.Identity;


var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<DishFinderDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.Password.RequiredLength = 8;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireDigit = true;
        options.Password.RequireNonAlphanumeric = true;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<DishFinderDbContext>();

builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.Zero;
});


// Add services to the container.
builder.Services.AddControllersWithViews();

builder.Services.AddDistributedMemoryCache(); //For local sessions used in adding to cart
builder.Services.AddSession();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IStallService, StallService>();
builder.Services.AddScoped<IMenuItemService, MenuItemService>();
builder.Services.AddScoped<IReviewService, ReviewService>();
builder.Services.AddScoped<IUserManagementService, UserManagementService>();
builder.Services.AddScoped<IAdminService, AdminService>();

builder.Services.AddRazorPages(options =>
{
    // Clean URL for the Profile page instead of /Identity/Account/Manage
    options.Conventions.AddAreaPageRoute("Identity", "/Account/Manage/Index", "Account");
}); //For the Accounts pages

var app = builder.Build();

using (var scope = app.Services.CreateScope()) 
{
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

    string[] roles = { "Customer", "Vendor", "Admin" };
    foreach (var role in roles)
    {
        //  if the role doesn't exist (await roleManager.RoleExistsAsync(role)),
        //       create it (await roleManager.CreateAsync(new IdentityRole(role)))
        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new IdentityRole(role));
        }
    }
    var adminEmail = builder.Configuration["AdminAccount:Email"];
    var adminPassword = builder.Configuration["AdminAccount:Password"];
    // if both are set AND no user with that email exists (await userManager.FindByEmailAsync):
    //   - new ApplicationUser { UserName = adminEmail, Email = adminEmail, EmailConfirmed = true }
    //   - await userManager.CreateAsync(user, adminPassword)
    //   - await userManager.AddToRoleAsync(user, "Admin")
    if (adminEmail != null && adminPassword != null && (await userManager.FindByEmailAsync(adminEmail)) == null)
    {
        var user = new ApplicationUser { UserName = adminEmail, Email = adminEmail, EmailConfirmed = true, FirstName = "Admin", CreatedAt = DateTime.UtcNow };
        var createResult = await userManager.CreateAsync(user, adminPassword);
        if (createResult.Succeeded)
        {
            var roleResult = await userManager.AddToRoleAsync(user, "Admin");
            if (!roleResult.Succeeded)
            {
                app.Logger.LogError("Failed to assign Admin role to seeded admin: {Errors}",
                    string.Join(", ", roleResult.Errors.Select(e => e.Description)));
            }
        }
        else
        {
            app.Logger.LogError("Failed to seed admin account: {Errors}",
                string.Join(", ", createResult.Errors.Select(e => e.Description)));
        }
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();

app.UseAuthorization();

// Serve runtime-uploaded images from wwwroot (MapStaticAssets only serves build-time files)
app.UseStaticFiles();
app.MapStaticAssets();

app.UseSession(); //For sessions as well

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Stalls}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages().WithStaticAssets();

app.Run();
