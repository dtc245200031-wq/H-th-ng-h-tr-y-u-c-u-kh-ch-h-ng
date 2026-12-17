using SupportApi.Contracts;

namespace SupportApi.Services;

public interface ITicketService
{
    Task<IReadOnlyList<TicketResponse>> GetAllAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<TicketResponse>> GetByRequesterAsync(
        string requesterId,
        CancellationToken cancellationToken);
    Task<TicketResponse?> GetByIdAsync(int id, CancellationToken cancellationToken);
    Task<TicketResponse> CreateAsync(
        CreateTicketRequest request,
        CancellationToken cancellationToken);
    Task<TicketMutationResult?> QueueAsync(int id, CancellationToken cancellationToken);
    Task<TicketMutationResult?> AssignAsync(
        int id,
        AssignTicketRequest request,
        CancellationToken cancellationToken);
    Task<TicketMutationResult?> UpdateStatusAsync(
        int id,
        UpdateTicketStatusRequest request,
        CancellationToken cancellationToken);
}
