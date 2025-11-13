using Microsoft.AspNetCore.Identity;
using BCSApp.Models;

namespace BCSApp.Data
{
    public static class SeedData
    {
        public static async System.Threading.Tasks.Task Initialize(ApplicationDbContext context, UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager)
        {
            // Ensure database is created
            await context.Database.EnsureCreatedAsync();

            // Seed roles
            string[] roles = { "Admin", "ProjectManager", "Contractor", "Client" };
            foreach (string role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            // Seed default users
            await SeedDefaultUsers(userManager);

            await context.SaveChangesAsync();
        }

        private static async System.Threading.Tasks.Task SeedDefaultUsers(UserManager<ApplicationUser> userManager)
        {
            // Admin user
            var adminUser = await userManager.FindByEmailAsync("admin@majoko.co.za");
            if (adminUser == null)
            {
                adminUser = new ApplicationUser
                {
                    UserName = "admin@majoko.co.za",
                    Email = "admin@majoko.co.za",
                    FirstName = "System",
                    LastName = "Administrator",
                    Role = "Admin",
                    Company = "Dr Majoko Projects (Pty) Ltd",
                    Phone = "+27123456789",
                    IsActive = true,
                    EmailConfirmed = true
                };
                var result = await userManager.CreateAsync(adminUser, "Admin123!");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(adminUser, "Admin");
                }
            }

            // Project Manager user
            var pmUser = await userManager.FindByEmailAsync("pm@majoko.co.za");
            if (pmUser == null)
            {
                pmUser = new ApplicationUser
                {
                    UserName = "pm@majoko.co.za",
                    Email = "pm@majoko.co.za",
                    FirstName = "John",
                    LastName = "Manager",
                    Role = "ProjectManager",
                    Company = "Dr Majoko Projects (Pty) Ltd",
                    Phone = "+27123456790",
                    IsActive = true,
                    EmailConfirmed = true
                };
                var result = await userManager.CreateAsync(pmUser, "PM123!");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(pmUser, "ProjectManager");
                }
            }

            // Contractor user
            var contractorUser = await userManager.FindByEmailAsync("contractor@majoko.co.za");
            if (contractorUser == null)
            {
                contractorUser = new ApplicationUser
                {
                    UserName = "contractor@majoko.co.za",
                    Email = "contractor@majoko.co.za",
                    FirstName = "Mike",
                    LastName = "Builder",
                    Role = "Contractor",
                    Company = "BuildRight Construction",
                    Phone = "+27123456791",
                    IsActive = true,
                    EmailConfirmed = true
                };
                var result = await userManager.CreateAsync(contractorUser, "Contractor123!");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(contractorUser, "Contractor");
                }
            }

            // Client user
            var clientUser = await userManager.FindByEmailAsync("client@example.com");
            if (clientUser == null)
            {
                clientUser = new ApplicationUser
                {
                    UserName = "client@example.com",
                    Email = "client@example.com",
                    FirstName = "Sarah",
                    LastName = "Johnson",
                    Role = "Client",
                    Company = "Johnson Properties",
                    Phone = "+27123456792",
                    IsActive = true,
                    EmailConfirmed = true
                };
                var result = await userManager.CreateAsync(clientUser, "Client123!");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(clientUser, "Client");
                }
            }
        }
    }
}
