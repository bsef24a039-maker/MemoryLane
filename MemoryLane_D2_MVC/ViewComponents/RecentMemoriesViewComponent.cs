
using MemoryLane_D2_MVC.Interfaces;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace MemoryLane_D2_MVC.ViewComponents;

public class RecentMemoriesViewComponent : ViewComponent
{
    private readonly IMemoryRepository _memoryRepository;

    public RecentMemoriesViewComponent(
        IMemoryRepository memoryRepository)
    {
        _memoryRepository = memoryRepository;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var userId = HttpContext.User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
        {
            return Content("");
        }

        var memories = await _memoryRepository.GetByUserIdAsync(
            userId, null, null);

        var recentMemories = memories.Take(3).ToList();

        return View(recentMemories);
    }
}
