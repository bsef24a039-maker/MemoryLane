
using MemoryLane_D2_MVC.Models;

namespace MemoryLane_D2_MVC.Models;

public class AdminDashboardViewModel
{
    public int TotalUsers { get; set; }

    public int TotalMemories { get; set; }

    public IEnumerable<ApplicationUser> RecentUsers { get; set; }
        = new List<ApplicationUser>();
}

