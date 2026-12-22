
using MemoryLane_D2_MVC.Data;
using MemoryLane_D2_MVC.Interfaces;
using MemoryLane_D2_MVC.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MemoryLane_D2_MVC.Controllers;

[Authorize(Policy = "AdminManagement")]
public class AdminController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IUserRepository _userRepository;
    private readonly UserManager<ApplicationUser> _userManager;

    public AdminController(
        ApplicationDbContext db,
        IUserRepository userRepository,
        UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userRepository = userRepository;
        _userManager = userManager;
    }

    // Admin Dashboard
    public async Task<IActionResult> Index()
    {
        var model = new AdminDashboardViewModel
        {
            TotalUsers = await _userRepository.GetUserCountAsync(),
            TotalMemories = await _db.Memories.CountAsync(),
            RecentUsers = await _userRepository.GetRecentUsersAsync(5)
        };

        return View(model);
    }

    // Display all registered users and their roles
    public async Task<IActionResult> Users()
    {
        var users = await _userManager.Users
            .OrderBy(u => u.Email)
            .ToListAsync();

        var userList = new List<AdminUserViewModel>();

        foreach (var user in users)
        {
            userList.Add(new AdminUserViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email,
                UserName = user.UserName,
                Roles = await _userManager.GetRolesAsync(user)
            });
        }

        return View(userList);
    }

    // Add or remove the normal User role
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateUserRole(
        string userId, bool addToRole)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return BadRequest();

        var user = await _userManager.FindByIdAsync(userId);

        if (user == null)
            return NotFound();

        // Never modify an administrator through this action
        if (await _userManager.IsInRoleAsync(user, "Admin"))
        {
            TempData["AdminMessage"] =
                "Administrator roles cannot be changed here.";

            return RedirectToAction(nameof(Users));
        }

        IdentityResult result;

        if (addToRole)
        {
            if (await _userManager.IsInRoleAsync(user, "User"))
            {
                TempData["AdminMessage"] =
                    "This account already has the User role.";

                return RedirectToAction(nameof(Users));
            }

            result = await _userManager.AddToRoleAsync(user, "User");
        }
        else
        {
            if (!await _userManager.IsInRoleAsync(user, "User"))
            {
                TempData["AdminMessage"] =
                    "This account does not have the User role.";

                return RedirectToAction(nameof(Users));
            }

            result = await _userManager.RemoveFromRoleAsync(user, "User");
        }

        TempData["AdminMessage"] = result.Succeeded
            ? "User role updated successfully."
            : string.Join(" ", result.Errors.Select(e => e.Description));

        return RedirectToAction(nameof(Users));
    }
}
