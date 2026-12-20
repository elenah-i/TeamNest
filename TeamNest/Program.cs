using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeamNest.Authorization;
using TeamNest.Data;
using TeamNest.Hubs;
using TeamNest.Identity;
using TeamNest.Middleware;
using TeamNest.Models;
using TeamNest.Models.Entities;
using TeamNest.Repositories;
using TeamNest.Repositories.Generic;
using TeamNest.Services;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");

// ---------------------------------------------------------------
// 1. EF Core: used ONLY for Identity tables and for creating the
//    database schema with migrations. App data goes through Dapper.
// ---------------------------------------------------------------
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// ---------------------------------------------------------------
// 2. Identity with our customized user (ApplicationUser)
// ---------------------------------------------------------------
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;

        options.User.RequireUniqueEmail = true;

        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);

        options.SignIn.RequireConfirmedAccount = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders()
    // Adds OrganizationId and FullName to the login cookie as claims
    .AddClaimsPrincipalFactory<AppClaimsPrincipalFactory>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.SlidingExpiration = true;
});

// Every minute, Identity re-checks the login cookie against the database and rebuilds its claims.
// So a role or permission change reaches the user within a minute, and a locked or removed user
// (whose security stamp we change) is signed out within a minute.
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
    options.ValidationInterval = TimeSpan.FromMinutes(1));

// ---------------------------------------------------------------
// 3. Authorization: role-based, claim-based and policy-based
// ---------------------------------------------------------------
builder.Services.AddAuthorization(options =>
{
    // Role-based policies (a policy that only checks roles)
    options.AddPolicy(AppPolicies.CanManageProjects,
        policy => policy.RequireRole(AppRoles.Owner, AppRoles.Admin));

    options.AddPolicy(AppPolicies.OwnerOnly,
        policy => policy.RequireRole(AppRoles.Owner));

    // Claim-based: the user must have an OrganizationId claim (platform admins don't)
    options.AddPolicy(AppPolicies.HasWorkspace,
        policy => policy.RequireAuthenticatedUser()
                        .RequireClaim(AppClaimTypes.OrganizationId));

    // Claim + role: Owners, or anyone the Owner gave the "invite_members" permission claim
    options.AddPolicy(AppPolicies.CanInviteMembers,
        policy => policy.RequireAssertion(context =>
            context.User.IsInRole(AppRoles.Owner)
            || context.User.HasClaim(AppClaimTypes.Permission, AppPermissions.InviteMembers)));

    // Custom requirement checked by TaskMoveAuthorizationHandler (needs the task as a "resource")
    options.AddPolicy(AppPolicies.CanMoveTask,
        policy => policy.AddRequirements(new TaskMoveRequirement()));
});
builder.Services.AddSingleton<IAuthorizationHandler, TaskMoveAuthorizationHandler>();

// AJAX requests send the anti-forgery token in this header
builder.Services.AddAntiforgery(options => options.HeaderName = "RequestVerificationToken");

// ---------------------------------------------------------------
// 4. Our own services (Dependency Injection)
// ---------------------------------------------------------------
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<ISqlConnectionFactory>(new SqlConnectionFactory(connectionString));
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();

// Generic repository: one registration covers IRepository<Project>, IRepository<TaskItem>, ...
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));

// Specific repositories (inherit from Repository<T> and add their own queries)
builder.Services.AddScoped<IOrganizationRepository, OrganizationRepository>();
builder.Services.AddScoped<IProjectRepository, ProjectRepository>();
builder.Services.AddScoped<ITaskRepository, TaskRepository>();
builder.Services.AddScoped<INotificationRepository, NotificationRepository>();

// Platform-wide queries for the Admin portal (not tenant-filtered)
builder.Services.AddScoped<IAdminRepository, AdminRepository>();

// ---------------------------------------------------------------
// 5. In-memory cache, Session and SignalR
// ---------------------------------------------------------------
builder.Services.AddMemoryCache();
builder.Services.AddScoped<IWorkspaceCache, WorkspaceCache>();

// Session stores its data in a cache on the server; the browser only holds a session cookie
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.Name = ".TeamNest.Session";
    options.Cookie.HttpOnly = true;     // JavaScript can't read it
    options.Cookie.IsEssential = true;  // needed for the app to work
});
builder.Services.AddScoped<IRecentProjectsService, RecentProjectsService>();

builder.Services.AddSignalR();
builder.Services.AddScoped<INotificationService, NotificationService>();

builder.Services.AddControllersWithViews(options =>
{
    // Every POST/PUT/DELETE must carry a valid anti-forgery token
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

var app = builder.Build();

// Create the roles and the platform admin account if they don't exist yet
await DbSeeder.SeedRolesAsync(app.Services);
await DbSeeder.SeedSuperAdminAsync(app.Services, app.Configuration);

// ---------------------------------------------------------------
// 6. HTTP request pipeline (middleware order matters!)
// ---------------------------------------------------------------
app.UseRequestTiming();      // custom: first, so it times everything below it
app.UseSecurityHeaders();    // custom: security headers on every response, error pages included

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/Home/Status/{0}");
app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseSuspendedWorkspaceCheck();   // custom: needs the signed-in user, so it comes after authentication
app.UseAuthorization();

app.UseSession();   // after routing and auth, before the endpoints that use HttpContext.Session

// Admin portal: /Admin/{controller}/{action} goes to the controllers in Areas/Admin
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// SignalR endpoint that the browser connects to
app.MapHub<NotificationHub>("/hubs/notifications");

app.Run();
