using Dockwise.API.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dockwise.API.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<AnalysisRecord> AnalysisRecords => Set<AnalysisRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AnalysisRecord>(entity =>
        {
            entity.HasIndex(e => e.SessionId)
                  .HasDatabaseName("ix_analysis_records_session_id");

            entity.HasIndex(e => e.CreatedAt)
                  .HasDatabaseName("ix_analysis_records_created_at");

            entity.Property(e => e.ReportJson)
                  .HasColumnType("jsonb");
        });
    }
}