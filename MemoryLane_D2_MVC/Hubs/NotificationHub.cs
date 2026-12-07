
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace MemoryLane_D2_MVC.Hubs;

[Authorize]
public class NotificationHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        string userId = Context.UserIdentifier!;

        await Groups.AddToGroupAsync(
            Context.ConnectionId,
            userId);

        await base.OnConnectedAsync();
    }
}
