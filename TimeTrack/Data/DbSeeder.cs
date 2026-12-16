using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using TimeTrack.Web.Models;

namespace TimeTrack.Web.Data;

public static class DbSeeder
{
    private static readonly string[] DevelopmentSeedEmails =
    {
        "umesh@atisunya.co",
        "atul@atisunya.co",
        "hr@atisunya.co"
    };

    public static async Task SeedAsync(IServiceProvider services)
    {
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var db = services.GetRequiredService<ApplicationDbContext>();
        var configuration = services.GetRequiredService<IConfiguration>();
        var environment = services.GetRequiredService<IHostEnvironment>();

        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                EnsureSucceeded(await roleManager.CreateAsync(new IdentityRole(role)), $"Creating role {role}");
            }
        }

        if (!environment.IsDevelopment())
        {
            await SeedProductionAdminAsync(userManager, configuration);
            return;
        }

        var password = configuration["Seed:DefaultPassword"];
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Configure Seed:DefaultPassword using local user secrets or Development environment variables before creating Development accounts.");
        }

        var seedUsers = new (string Email, string LegacyEmail, string FullName, string Designation, string Role)[]
        {
            ("umesh@atisunya.co", "", "Umesh Pandit", "Administrator", Roles.Admin),
            ("atul@atisunya.co", "", "Atul Verma", "Delivery Manager", Roles.Manager),
            ("hr@atisunya.co", "", "Prachi", "HR Manager", Roles.HR)
        };

        foreach (var seed in seedUsers)
        {
            var user = await userManager.FindByEmailAsync(seed.Email);
            if (user is null && !string.IsNullOrEmpty(seed.LegacyEmail))
            {
                user = await userManager.FindByEmailAsync(seed.LegacyEmail);
                if (user is not null)
                {
                    user.UserName = seed.Email;
                    user.Email = seed.Email;
                    EnsureSucceeded(await userManager.UpdateAsync(user), $"Updating seeded user {seed.Email}");

                    var resetToken = await userManager.GeneratePasswordResetTokenAsync(user);
                    EnsureSucceeded(await userManager.ResetPasswordAsync(user, resetToken, password), $"Resetting seeded user password for {seed.Email}");
                }
            }

            if (user is not null)
            {
                if (user.FullName != seed.FullName || user.Designation != seed.Designation)
                {
                    user.FullName = seed.FullName;
                    user.Designation = seed.Designation;
                    EnsureSucceeded(await userManager.UpdateAsync(user), $"Updating seeded user profile for {seed.Email}");
                }

                continue;
            }

            user = new ApplicationUser
            {
                UserName = seed.Email,
                Email = seed.Email,
                EmailConfirmed = true,
                FullName = seed.FullName,
                Designation = seed.Designation,
                IsActive = true
            };

            EnsureSucceeded(await userManager.CreateAsync(user, password), $"Creating seeded user {seed.Email}");
            EnsureSucceeded(await userManager.AddToRoleAsync(user, seed.Role), $"Assigning role {seed.Role} to {seed.Email}");
        }

        await RemoveLegacyTestAccountsAsync(userManager, db);

        if (!await db.Projects.AnyAsync())
        {
            db.Projects.AddRange(
                new Project { Name = "Alpha - Banking Portal" },
                new Project { Name = "Beta - Mobile App" },
                new Project { Name = "Gamma - ERP Integration" },
                new Project { Name = "Internal - Training" },
                new Project { Name = "Support - Client Tickets" });
            await db.SaveChangesAsync();
        }
    }

    private static async Task RemoveLegacyTestAccountsAsync(
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext db)
    {
        var legacyAccounts = await userManager.Users
            .Where(user => user.Email != null && user.Email.EndsWith("@test.com"))
            .ToListAsync();
        if (legacyAccounts.Count == 0)
        {
            return;
        }

        var legacyUserIds = legacyAccounts.Select(user => user.Id).ToArray();
        await using var transaction = await db.Database.BeginTransactionAsync();

        var ownedTimesheets = await db.Timesheets
            .Where(timesheet => legacyUserIds.Contains(timesheet.UserId))
            .ToListAsync();
        var reviewedTimesheets = await db.Timesheets
            .Where(timesheet => timesheet.ReviewedById != null && legacyUserIds.Contains(timesheet.ReviewedById))
            .ToListAsync();

        foreach (var timesheet in reviewedTimesheets.Where(timesheet => !legacyUserIds.Contains(timesheet.UserId)))
        {
            timesheet.ReviewedById = null;
        }

        db.Timesheets.RemoveRange(ownedTimesheets);
        await db.SaveChangesAsync();

        foreach (var account in legacyAccounts)
        {
            EnsureSucceeded(await userManager.DeleteAsync(account), $"Deleting legacy Development account {account.Email}");
        }

        await transaction.CommitAsync();
    }

    private static async Task SeedProductionAdminAsync(
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration)
    {
        // The configured production admin may legitimately reuse an email from the demo list,
        // so it is exempt from the demo-account guard.
        var configuredAdminEmail = configuration["Seed:AdminEmail"]?.Trim().ToUpperInvariant();
        var demoUsersPresent = await userManager.Users
            .AnyAsync(user => user.Email != null
                && user.NormalizedEmail != configuredAdminEmail
                && (DevelopmentSeedEmails.Contains(user.Email) || user.Email.EndsWith("@test.com")));
        if (demoUsersPresent)
        {
            throw new InvalidOperationException(
                "Development demo accounts exist in the production database. Remove those accounts before starting the production application.");
        }

        var activeAdmins = await userManager.GetUsersInRoleAsync(Roles.Admin);
        if (activeAdmins.Any(admin => admin.IsActive))
        {
            return;
        }

        var email = configuration["Seed:AdminEmail"]?.Trim();
        var password = configuration["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "No active administrator exists. Configure Seed:AdminEmail and Seed:AdminPassword as deployment secrets to provision the initial production administrator.");
        }

        var admin = await userManager.FindByEmailAsync(email);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = "TimeTrack Administrator",
                Designation = "Administrator",
                IsActive = true
            };

            EnsureSucceeded(await userManager.CreateAsync(admin, password), $"Creating production administrator {email}");
        }
        else if (!admin.IsActive)
        {
            throw new InvalidOperationException("The configured production administrator account exists but is inactive.");
        }

        if (!await userManager.IsInRoleAsync(admin, Roles.Admin))
        {
            EnsureSucceeded(await userManager.AddToRoleAsync(admin, Roles.Admin), $"Assigning the administrator role to {email}");
        }
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(error => error.Description));
            throw new InvalidOperationException($"{operation} failed: {errors}");
        }
    }
}
