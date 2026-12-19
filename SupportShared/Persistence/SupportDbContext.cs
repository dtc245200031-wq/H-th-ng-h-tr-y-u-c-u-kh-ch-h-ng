using Microsoft.EntityFrameworkCore;
using SupportShared.Models;

namespace SupportShared.Persistence;

public sealed class SupportDbContext(DbContextOptions<SupportDbContext> options) : DbContext(options)
{
    public DbSet<SupportTicket> Tickets => Set<SupportTicket>();
    public DbSet<TicketHistoryEntry> TicketHistory => Set<TicketHistoryEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var ticket = modelBuilder.Entity<SupportTicket>();
        ticket.HasKey(item => item.Id);
        ticket.Property(item => item.RequesterId).HasMaxLength(100).IsRequired();
        ticket.Property(item => item.Subject).HasMaxLength(200).IsRequired();
        ticket.Property(item => item.Description).HasMaxLength(5000).IsRequired();
        ticket.Property(item => item.Priority).HasConversion<string>().HasMaxLength(20);
        ticket.Property(item => item.Status).HasConversion<string>().HasMaxLength(20);
        ticket.Property(item => item.AssigneeId).HasMaxLength(100);
        ticket.Property(item => item.AssigneeGroup).HasMaxLength(100);
        ticket.Property(item => item.CreatedAt).HasConversion(
            value => value.ToUnixTimeMilliseconds(),
            value => DateTimeOffset.FromUnixTimeMilliseconds(value));
        ticket.Property(item => item.UpdatedAt).HasConversion(
            value => value.ToUnixTimeMilliseconds(),
            value => DateTimeOffset.FromUnixTimeMilliseconds(value));
        ticket.HasMany(item => item.History)
            .WithOne()
            .HasForeignKey(item => item.TicketId)
            .OnDelete(DeleteBehavior.Cascade);
        ticket.HasIndex(item => item.RequesterId);
        ticket.HasIndex(item => item.CreatedAt);

        var history = modelBuilder.Entity<TicketHistoryEntry>();
        history.HasKey(item => item.Id);
        history.Property(item => item.Status).HasConversion<string>().HasMaxLength(20);
        history.Property(item => item.AssigneeId).HasMaxLength(100);
        history.Property(item => item.AssigneeGroup).HasMaxLength(100);
        history.Property(item => item.Action).HasMaxLength(200).IsRequired();
        history.Property(item => item.At).HasConversion(
            value => value.ToUnixTimeMilliseconds(),
            value => DateTimeOffset.FromUnixTimeMilliseconds(value));
    }
}
