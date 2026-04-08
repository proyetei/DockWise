using Dockwise.API.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dockwise.API.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<AnalysisRecord> AnalysisRecords => Set<AnalysisRecord>();
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AnalysisRecord>(entity =>
        {
            entity.HasIndex(e => e.SessionId)
                  .HasDatabaseName("ix_analysis_records_session_id");

            entity.HasIndex(e => e.CreatedAt)
                  .HasDatabaseName("ix_analysis_records_created_at");

            entity.HasIndex(e => e.UserId)
                  .HasDatabaseName("ix_analysis_records_user_id");

            entity.Property(e => e.ReportJson)
                  .HasColumnType("jsonb");

            entity.HasOne(e => e.User)
                  .WithMany(u => u.AnalysisRecords)
                  .HasForeignKey(e => e.UserId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(u => u.Email)
                  .IsUnique()
                  .HasDatabaseName("ix_users_email");
        });
    }
}
