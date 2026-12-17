using System.ComponentModel.DataAnnotations;
using SupportShared.Models;

namespace SupportApi.Contracts;

/// <summary>Payload for creating a customer support request.</summary>
public sealed record CreateTicketRequest
{
    [Required, StringLength(100)]
    public required string RequesterId { get; init; }

    [Required, StringLength(200)]
    public required string Subject { get; init; }

    [Required, StringLength(5000)]
    public required string Description { get; init; }

    public TicketPriority Priority { get; init; } = TicketPriority.Normal;
}

/// <summary>Payload for manually assigning a support request.</summary>
public sealed record AssignTicketRequest
{
    [Required, StringLength(100)]
    public required string AssigneeId { get; init; }

    [StringLength(100)]
    public string? AssigneeGroup { get; init; }
}

/// <summary>Payload for changing the status of a support request.</summary>
public sealed record UpdateTicketStatusRequest
{
    public required TicketStatus Status { get; init; }
}

/// <summary>Support request data returned by the API.</summary>
public sealed record TicketResponse(
    int Id,
    string RequesterId,
    string Subject,
    string Description,
    TicketPriority Priority,
    TicketStatus Status,
    string? AssigneeId,
    string? AssigneeGroup,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<TicketHistoryResponse> History);

public sealed record TicketMutationResult(
    TicketResponse Ticket,
    bool StatusChanged,
    bool AssigneeChanged);

/// <summary>A recorded change to a support request.</summary>
public sealed record TicketHistoryResponse(
    DateTimeOffset At,
    TicketStatus Status,
    string? AssigneeId,
    string? AssigneeGroup,
    string Action);
