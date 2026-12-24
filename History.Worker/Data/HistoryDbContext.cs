using History.Worker.Models;
using Microsoft.EntityFrameworkCore;

namespace History.Worker.Data;

public class HistoryDbContext : DbContext
{
    public HistoryDbContext(DbContextOptions<HistoryDbContext> options)
        : base(options)
    {
    }

    public DbSet<Conversation> Conversations => Set<Conversation>();

    public DbSet<ChatMessage> Messages => Set<ChatMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Conversation>()
            .ToTable("Conversations")
            .HasMany(c => c.Messages)
            .WithOne(m => m.Conversation)
            .HasForeignKey(m => m.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Conversation>()
            .Property(c => c.Status)
            .HasMaxLength(20);

        modelBuilder.Entity<ChatMessage>()
            .ToTable("Messages")
            .Property(m => m.Content)
            .HasMaxLength(4000);
    }
}
