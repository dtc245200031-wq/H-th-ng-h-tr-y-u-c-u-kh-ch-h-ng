namespace SupportShared.Models;

public sealed class TicketHistoryEntry
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public DateTimeOffset At { get; set; }
    public TicketStatus Status { get; set; }
    public string? AssigneeId { get; set; }
    public string? AssigneeGroup { get; set; }
    public required string Action { get; set; }
}
