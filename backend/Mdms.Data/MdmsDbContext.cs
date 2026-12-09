using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Data;

public class MdmsDbContext(DbContextOptions<MdmsDbContext> options) : DbContext(options)
{
    public DbSet<Zone> Zones => Set<Zone>();
    public DbSet<User> Users => Set<User>();
    public DbSet<BillDay> BillDays => Set<BillDay>();
    public DbSet<PasswordHistory> PasswordHistory => Set<PasswordHistory>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Meter> Meters => Set<Meter>();
    public DbSet<MeterReading> MeterReadings => Set<MeterReading>();
    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<AutomaticAlertOccurrence> AutomaticAlertOccurrences => Set<AutomaticAlertOccurrence>();
    public DbSet<Bill> Bills => Set<Bill>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ZoneSettings> ZoneSettings => Set<ZoneSettings>();
    public DbSet<EnterpriseSettings> EnterpriseSettings => Set<EnterpriseSettings>();
    public DbSet<BulkCommandRequest> BulkCommandRequests => Set<BulkCommandRequest>();
    public DbSet<MeterCommand> MeterCommands => Set<MeterCommand>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.UseIdentityAlwaysColumns();
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MdmsDbContext).Assembly);

        // Rows are deactivated, not deleted, so a delete that would orphan rows must fail.
        foreach (var fk in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
        {
            fk.DeleteBehavior = DeleteBehavior.Restrict;
        }
        // Password history has no meaning without its user.
        modelBuilder.Entity<PasswordHistory>()
            .HasOne(p => p.User).WithMany(u => u.PasswordHistory)
            .OnDelete(DeleteBehavior.Cascade);

        // Daily lines are part of their bill.
        modelBuilder.Entity<BillDay>()
            .HasOne(d => d.Bill).WithMany(bill => bill.Days)
            .OnDelete(DeleteBehavior.Cascade);
            
        // Refresh tokens have no meaning without their user.
        modelBuilder.Entity<RefreshToken>()
            .HasOne(t => t.User).WithMany(u => u.RefreshTokens)
            .OnDelete(DeleteBehavior.Cascade);

        // Keep alert history when the administrator who changed its status is deleted.
        modelBuilder.Entity<Alert>()
            .HasOne<User>().WithMany().HasForeignKey(a => a.StatusChangedBy)
            .OnDelete(DeleteBehavior.SetNull);

        // Occurrences must outlive alert and audit cleanup, but need not outlive their meter.
        modelBuilder.Entity<AutomaticAlertOccurrence>()
            .HasOne<Meter>().WithMany().HasForeignKey(occurrence => occurrence.MeterId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
