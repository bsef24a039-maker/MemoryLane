
namespace MemoryLane_D2_MVC.Models;

public class AdminUserViewModel
{
    public string Id { get; set; } = "";

    public string? FullName { get; set; }

    public string? Email { get; set; }

    public string? UserName { get; set; }

    public IList<string> Roles { get; set; } = new List<string>();
}
