using Microsoft.AspNetCore.SignalR;

namespace NotificationService;

public sealed class TicketHub : Hub
{
    private const string UserGroupKey = "notification-user-group";
    private const string TeamGroupKey = "notification-team-group";

    public async Task SetNotificationSubscription(string? userId, string? teamName)
    {
        var normalizedUserId = Normalize(userId);
        var normalizedTeamName = Normalize(teamName);

        await ReplaceGroupAsync(UserGroupKey, normalizedUserId, "user:");
        await ReplaceGroupAsync(TeamGroupKey, normalizedTeamName, "team:");
    }

    private async Task ReplaceGroupAsync(string itemKey, string? value, string groupPrefix)
    {
        if (Context.Items.TryGetValue(itemKey, out var previousValue) &&
            previousValue is string previousGroup)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, previousGroup);
        }

        if (value is null)
        {
            Context.Items.Remove(itemKey);
            return;
        }

        var groupName = $"{groupPrefix}{value}";
        await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
        Context.Items[itemKey] = groupName;
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
