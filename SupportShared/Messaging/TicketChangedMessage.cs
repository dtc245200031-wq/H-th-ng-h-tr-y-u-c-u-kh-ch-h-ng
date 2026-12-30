namespace SupportShared.Messaging;

public sealed record TicketChangedMessage(
    int TicketId,
    string? RequesterId = null,
    string? Status = null,
    string? AssigneeId = null,
    string? AssigneeGroup = null,
    string ChangeType = "Updated");
