using Microsoft.EntityFrameworkCore;

namespace AuditService.Data;

public class AuditDbContext : DbContext
{
    public AuditDbContext(DbContextOptions<AuditDbContext> options) : base(options) { }

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditLog>(e =>
        {
            e.ToTable("AuditLogs");
            e.HasKey(x => x.Id);
            e.Property(x => x.RoutingKey).IsRequired().HasMaxLength(100);
            e.Property(x => x.Payload).IsRequired().HasColumnType("nvarchar(max)");

            e.HasIndex(x => x.EventId).IsUnique();
            e.HasIndex(x => x.OcorridoEm);
            e.HasIndex(x => x.UserId);
            e.HasIndex(x => x.RoutingKey);
        });
    }

    // ---- Append-only: o histórico só cresce, nunca é editado nem apagado ----
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnsureAppendOnly();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnsureAppendOnly();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void EnsureAppendOnly()
    {
        if (ChangeTracker.Entries().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("O log de auditoria é somente de inclusão (append-only).");
    }
}
