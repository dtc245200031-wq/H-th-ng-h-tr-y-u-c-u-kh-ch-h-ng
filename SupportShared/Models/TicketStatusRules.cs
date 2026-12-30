namespace SupportShared.Models;

public static class TicketStatusRules
{
    public static bool IsValidTransition(TicketStatus current, TicketStatus next) =>
        current == next ||
        (current, next) switch
        {
            (TicketStatus.New, TicketStatus.Assigned) => true,
            (TicketStatus.Assigned, TicketStatus.InProgress) => true,
            (TicketStatus.InProgress, TicketStatus.Resolved) => true,
            _ => false
        };

    public static string GetValidationMessage(TicketStatus current, TicketStatus next) =>
        $"Không thể chuyển trạng thái từ {current} sang {next}.";
}
