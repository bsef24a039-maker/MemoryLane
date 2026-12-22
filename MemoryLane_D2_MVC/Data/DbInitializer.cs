
using MemoryLane_D2_MVC.Models;
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;

namespace MemoryLane_D2_MVC.Data;

public static class DbInitializer
{
    public static async Task SeedRolesAndAdminAsync(
        IServiceProvider services)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();

        // Create required roles
        foreach (var role in new[] { "Admin", "User" })
        {
            if (!await roles.RoleExistsAsync(role))
            {
                var result = await roles.CreateAsync(
                    new IdentityRole(role));

                if (!result.Succeeded)
                {
                    throw new Exception(
                        "Role creation failed: " +
                        string.Join(", ",
                            result.Errors.Select(e => e.Description)));
                }
            }
        }

        // Find or create Admin account
        const string adminEmail = "admin@memorylane.local";

        var admin = await users.FindByEmailAsync(adminEmail);

        if (admin == null)
        {
            admin = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = "MemoryLane Administrator",
                EmailConfirmed = true
            };

            var result = await users.CreateAsync(admin, "Admin@123");

            if (!result.Succeeded)
            {
                throw new Exception(
                    "Admin creation failed: " +
                    string.Join(", ",
                        result.Errors.Select(e => e.Description)));
            }
        }

        // Assign Admin role
        if (!await users.IsInRoleAsync(admin, "Admin"))
        {
            var result = await users.AddToRoleAsync(admin, "Admin");

            if (!result.Succeeded)
            {
                throw new Exception(
                    "Admin role assignment failed: " +
                    string.Join(", ",
                        result.Errors.Select(e => e.Description)));
            }
        }

        // Give Admin the ManageUsers permission claim
        await EnsureClaimAsync(
            users,
            admin,
            "Permission",
            "ManageUsers");

        // Assign User role to existing non-admin accounts
        var allUsers = users.Users.ToList();

        foreach (var user in allUsers)
        {
            if (user.Id == admin.Id)
            {
                continue;
            }

            if (!await users.IsInRoleAsync(user, "Admin") &&
                !await users.IsInRoleAsync(user, "User"))
            {
                var result = await users.AddToRoleAsync(user, "User");

                if (!result.Succeeded)
                {
                    throw new Exception(
                        "User role assignment failed: " +
                        string.Join(", ",
                            result.Errors.Select(e => e.Description)));
                }
            }
        }
    }

    private static async Task EnsureClaimAsync(
        UserManager<ApplicationUser> users,
        ApplicationUser user,
        string claimType,
        string claimValue)
    {
        var claims = await users.GetClaimsAsync(user);

        if (!claims.Any(c =>
            c.Type == claimType && c.Value == claimValue))
        {
            var result = await users.AddClaimAsync(
                user,
                new Claim(claimType, claimValue));

            if (!result.Succeeded)
            {
                throw new Exception(
                    "Claim assignment failed: " +
                    string.Join(", ",
                        result.Errors.Select(e => e.Description)));
            }
        }
    }
}
