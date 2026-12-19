namespace SupportShared.Models;

public sealed class SupportTicket
{
    public int Id { get; set; }
    public required string RequesterId { get; set; }
    public required string Subject { get; set; }
    public required string Description { get; set; }
    public TicketPriority Priority { get; set; } = TicketPriority.Normal;
    public TicketStatus Status { get; set; } = TicketStatus.New;
    public string? AssigneeId { get; set; }
    public string? AssigneeGroup { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public List<TicketHistoryEntry> History { get; } = [];
}
