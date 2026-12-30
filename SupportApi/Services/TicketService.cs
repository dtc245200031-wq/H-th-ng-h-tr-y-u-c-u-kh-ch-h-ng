using Microsoft.EntityFrameworkCore;
using SupportApi.Contracts;
using SupportShared.Models;
using SupportShared.Persistence;

namespace SupportApi.Services;

public sealed class TicketService(SupportDbContext database) : ITicketService
{
    public async Task<IReadOnlyList<TicketResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        var tickets = await database.Tickets
            .AsNoTracking()
            .Include(ticket => ticket.History)
            .OrderByDescending(ticket => ticket.CreatedAt)
            .ToListAsync(cancellationToken);
        return tickets.Select(ToResponse).ToList();
    }

    public async Task<IReadOnlyList<TicketResponse>> GetByRequesterAsync(
        string requesterId,
        CancellationToken cancellationToken)
    {
        var tickets = await database.Tickets
            .AsNoTracking()
            .Include(ticket => ticket.History)
            .Where(ticket => ticket.RequesterId == requesterId)
            .OrderByDescending(ticket => ticket.CreatedAt)
            .ToListAsync(cancellationToken);
        return tickets.Select(ToResponse).ToList();
    }

    public async Task<TicketResponse?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var ticket = await database.Tickets
            .AsNoTracking()
            .Include(item => item.History)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        return ticket is null ? null : ToResponse(ticket);
    }

    public async Task<TicketResponse> CreateAsync(
        CreateTicketRequest request,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var ticket = new SupportTicket
        {
            RequesterId = request.RequesterId.Trim(),
            Subject = request.Subject.Trim(),
            Description = request.Description.Trim(),
            Priority = request.Priority,
            Status = TicketStatus.New,
            CreatedAt = now,
            UpdatedAt = now
        };
        ticket.History.Add(new TicketHistoryEntry
        {
            At = now,
            Status = ticket.Status,
            Action = "Created"
        });

        database.Tickets.Add(ticket);
        await database.SaveChangesAsync(cancellationToken);
        return ToResponse(ticket);
    }

    public async Task<TicketMutationResult?> QueueAsync(int id, CancellationToken cancellationToken)
    {
        var ticket = await GetTrackedAsync(id, cancellationToken);
        if (ticket is null)
            return null;

        var statusChanged = ticket.Status != TicketStatus.New;
        var assigneeChanged = ticket.AssigneeId is not null || ticket.AssigneeGroup is not null;
        if (!statusChanged && !assigneeChanged)
            return ToMutationResult(ticket, statusChanged, assigneeChanged);

        ticket.Status = TicketStatus.New;
        ticket.AssigneeId = null;
        ticket.AssigneeGroup = null;
        ticket.UpdatedAt = DateTimeOffset.UtcNow;
        AddHistory(ticket, "Added to support queue");
        await database.SaveChangesAsync(cancellationToken);
        return ToMutationResult(ticket, statusChanged, assigneeChanged);
    }

    public async Task<TicketMutationResult?> AssignAsync(
        int id,
        AssignTicketRequest request,
        CancellationToken cancellationToken)
    {
        var ticket = await GetTrackedAsync(id, cancellationToken);
        if (ticket is null)
            return null;

        var assigneeId = request.AssigneeId.Trim();
        var assigneeGroup = string.IsNullOrWhiteSpace(request.AssigneeGroup)
            ? null
            : request.AssigneeGroup.Trim();
        var assigneeChanged =
            !string.Equals(ticket.AssigneeId, assigneeId, StringComparison.Ordinal) ||
            !string.Equals(ticket.AssigneeGroup, assigneeGroup, StringComparison.Ordinal);
        var statusChanged = ticket.Status != TicketStatus.Assigned;
        if (!statusChanged && !assigneeChanged)
            return ToMutationResult(ticket, statusChanged, assigneeChanged);

        ticket.AssigneeId = assigneeId;
        ticket.AssigneeGroup = assigneeGroup;
        ticket.Status = TicketStatus.Assigned;
        ticket.UpdatedAt = DateTimeOffset.UtcNow;
        AddHistory(ticket, "Manually assigned");
        await database.SaveChangesAsync(cancellationToken);
        return ToMutationResult(ticket, statusChanged, assigneeChanged);
    }

    public async Task<TicketMutationResult?> UpdateStatusAsync(
        int id,
        UpdateTicketStatusRequest request,
        CancellationToken cancellationToken)
    {
        var ticket = await GetTrackedAsync(id, cancellationToken);
        if (ticket is null)
            return null;

        var statusChanged = ticket.Status != request.Status;
        if (!statusChanged)
            return ToMutationResult(ticket, statusChanged, assigneeChanged: false);

        ticket.Status = request.Status;
        ticket.UpdatedAt = DateTimeOffset.UtcNow;
        AddHistory(ticket, $"Status changed to {request.Status}");
        await database.SaveChangesAsync(cancellationToken);
        return ToMutationResult(ticket, statusChanged, assigneeChanged: false);
    }

    private static TicketMutationResult ToMutationResult(
        SupportTicket ticket,
        bool statusChanged,
        bool assigneeChanged) =>
        new(ToResponse(ticket), statusChanged, assigneeChanged);

    private Task<SupportTicket?> GetTrackedAsync(int id, CancellationToken cancellationToken) =>
        database.Tickets
            .Include(ticket => ticket.History)
            .SingleOrDefaultAsync(ticket => ticket.Id == id, cancellationToken);

    private static void AddHistory(SupportTicket ticket, string action) =>
        ticket.History.Add(new TicketHistoryEntry
        {
            At = ticket.UpdatedAt,
            Status = ticket.Status,
            AssigneeId = ticket.AssigneeId,
            AssigneeGroup = ticket.AssigneeGroup,
            Action = action
        });

    private static TicketResponse ToResponse(SupportTicket ticket) =>
        new(
            ticket.Id,
            ticket.RequesterId,
            ticket.Subject,
            ticket.Description,
            ticket.Priority,
            ticket.Status,
            ticket.AssigneeId,
            ticket.AssigneeGroup,
            ticket.CreatedAt,
            ticket.UpdatedAt,
            ticket.History
                .OrderBy(entry => entry.At)
                .ThenBy(entry => entry.Id)
                .Select(entry => new TicketHistoryResponse(
                    entry.At,
                    entry.Status,
                    entry.AssigneeId,
                    entry.AssigneeGroup,
                    entry.Action))
                .ToList());
}
