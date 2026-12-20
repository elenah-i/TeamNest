using Microsoft.AspNetCore.Identity;
using TeamNest.Models;
using TeamNest.Models.Entities;

namespace TeamNest.Data;

public static class DbSeeder
{
    /// <summary>Creates the Owner, Admin, Member and SuperAdmin roles on first run.</summary>
    public static async Task SeedRolesAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

        try
        {
            foreach (var role in AppRoles.All)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Could not create roles. Make sure you ran 'Update-Database' in Package Manager Console.");
        }
    }

    /// <summary>
    /// Creates the platform admin account (SuperAdmin role) used to log in to the Admin portal.
    /// Email and password come from the "SeedAdmin" section of appsettings.json
    /// (on Azure: the app settings SeedAdmin__Email and SeedAdmin__Password).
    /// Runs only if that account doesn't exist yet, so changing the password later in settings has no effect.
    /// </summary>
    public static async Task SeedSuperAdminAsync(IServiceProvider services, IConfiguration configuration)
    {
        var email = configuration["SeedAdmin:Email"];
        var password = configuration["SeedAdmin:Password"];
        var fullName = configuration["SeedAdmin:FullName"] ?? "Platform Admin";

        using var scope = services.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogInformation("SeedAdmin email or password is empty: no platform admin account was created.");
            return;
        }

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        try
        {
            if (await userManager.FindByEmailAsync(email) is not null)
            {
                return;
            }

            var admin = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = fullName,
                OrganizationId = null,   // a platform admin belongs to no workspace
                CreatedAt = DateTime.UtcNow
            };

            var result = await userManager.CreateAsync(admin, password);
            if (!result.Succeeded)
            {
                logger.LogError("Could not create the platform admin: {Errors}",
                    string.Join(" ", result.Errors.Select(e => e.Description)));
                return;
            }

            await userManager.AddToRoleAsync(admin, AppRoles.SuperAdmin);
            logger.LogInformation("Created platform admin account {Email}.", email);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not create the platform admin. Make sure the database is up to date.");
        }
    }
}
