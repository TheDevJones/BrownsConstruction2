using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using BCSApp.Models;

namespace BCSApp.ViewComponents
{
    public class UserRoleViewComponent : ViewComponent
    {
        private readonly UserManager<ApplicationUser> _userManager;

        public UserRoleViewComponent(UserManager<ApplicationUser> userManager)
        {
            _userManager = userManager;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                var user = await _userManager.GetUserAsync(HttpContext.User);
                if (user != null)
                {
                    ViewBag.UserRole = user.Role;
                    ViewBag.UserName = $"{user.FirstName} {user.LastName}";
                    ViewBag.UserEmail = user.Email;
                    return View(user);
                }
            }
            return View((ApplicationUser?)null);
        }
    }
}


