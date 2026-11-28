using Microsoft.EntityFrameworkCore;

namespace OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Inbox;

/// <summary>Marks a message as handled by a consumer (unique per consumer + business key).</summary>
public class ProcessedMessage
{
    public int Id { get; set; }
    public string Consumer { get; set; } = string.Empty;
    public string MessageKey { get; set; } = string.Empty;
    public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
}

public static class InboxModelExtensions
{
    public static void ApplyInboxConfiguration(this ModelBuilder builder)
    {
        builder.Entity<ProcessedMessage>(e =>
        {
            e.ToTable("processed_messages");
            e.HasKey(m => m.Id);
            e.Property(m => m.Id).HasColumnName("id").ValueGeneratedOnAdd();
            e.Property(m => m.Consumer).HasColumnName("consumer").HasMaxLength(100).IsRequired();
            e.Property(m => m.MessageKey).HasColumnName("message_key").HasMaxLength(200).IsRequired();
            e.Property(m => m.ProcessedAt).HasColumnName("processed_at");
            e.HasIndex(m => new { m.Consumer, m.MessageKey }).IsUnique().HasDatabaseName("ux_processed_messages_consumer_key");
        });
    }
}

public interface IInbox
{
    /// <summary>
    /// Runs <paramref name="work"/> at most once per (consumer, key). The work must stage its changes on the
    /// scoped DbContext without saving: the inbox row and those changes commit in ONE SaveChanges, so a
    /// redelivery either sees the row (skipped) or finds nothing committed (retried).
    /// Returns false when the message had already been processed.
    /// </summary>
    Task<bool> RunOnceAsync(string consumer, string key, Func<Task> work);
}

public class EfInbox(DbContext db) : IInbox
{
    public async Task<bool> RunOnceAsync(string consumer, string key, Func<Task> work)
    {
        if (await Exists(consumer, key)) return false;

        await work();
        db.Set<ProcessedMessage>().Add(new ProcessedMessage { Consumer = consumer, MessageKey = key });
        try
        {
            await db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            throw; // lost a race on the guarded entity: let the bus retry the message
        }
        catch (DbUpdateException)
        {
            // concurrent duplicate delivery won the unique index: nothing of ours was committed
            db.ChangeTracker.Clear();
            if (await Exists(consumer, key)) return false;
            throw;
        }
    }

    private Task<bool> Exists(string consumer, string key) =>
        db.Set<ProcessedMessage>().AsNoTracking().AnyAsync(m => m.Consumer == consumer && m.MessageKey == key);
}
