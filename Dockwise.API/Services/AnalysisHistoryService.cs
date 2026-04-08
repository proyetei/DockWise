using System.Text.Json;
using Dockwise.API.Data;
using Dockwise.API.Data.Entities;
using Dockwise.API.Models;
using Microsoft.EntityFrameworkCore;

namespace Dockwise.API.Services;

public interface IAnalysisHistoryService
{
    Task<AnalysisRecord> SaveAsync(string rawDockerfile, string? sessionId, AnalysisReport report, Guid? userId = null);
    Task<AnalysisReport?> GetByIdAsync(Guid id);
    Task<List<AnalysisReport>> GetBySessionAsync(string sessionId, int limit = 20);
    Task<List<AnalysisReport>> GetByUserAsync(Guid userId, int limit = 20);
}

public class AnalysisHistoryService : IAnalysisHistoryService
{
    private readonly AppDbContext _db;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented        = false,
    };

    public AnalysisHistoryService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<AnalysisRecord> SaveAsync(
        string rawDockerfile,
        string? sessionId,
        AnalysisReport report,
        Guid? userId = null)
    {
        var record = new AnalysisRecord
        {
            Id             = report.Id,
            SessionId      = sessionId,
            UserId         = userId,
            DockerfileRaw  = rawDockerfile,
            OverallScore   = report.OverallScore,
            ScoreSecurity  = report.ScoreBreakdown.Security,
            ScorePerf      = report.ScoreBreakdown.Performance,
            ScoreSize      = report.ScoreBreakdown.Size,
            ScoreMaint     = report.ScoreBreakdown.Maintainability,
            ViolationCount = report.ViolationSummary.Total,
            Grade          = report.Grade,
            ReportJson     = JsonSerializer.Serialize(report, JsonOptions),
            CreatedAt      = report.CreatedAt,
        };

        _db.AnalysisRecords.Add(record);
        await _db.SaveChangesAsync();

        return record;
    }

    public async Task<AnalysisReport?> GetByIdAsync(Guid id)
    {
        var record = await _db.AnalysisRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id);

        return record is null ? null : DeserializeReport(record.ReportJson);
    }

    public async Task<List<AnalysisReport>> GetBySessionAsync(string sessionId, int limit = 20)
    {
        var records = await _db.AnalysisRecords
            .AsNoTracking()
            .Where(r => r.SessionId == sessionId)
            .OrderByDescending(r => r.CreatedAt)
            .Take(Math.Min(limit, 50))
            .ToListAsync();

        return records
            .Select(r => DeserializeReport(r.ReportJson))
            .Where(r => r is not null)
            .Cast<AnalysisReport>()
            .ToList();
    }

    public async Task<List<AnalysisReport>> GetByUserAsync(Guid userId, int limit = 20)
    {
        var records = await _db.AnalysisRecords
            .AsNoTracking()
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.CreatedAt)
            .Take(Math.Min(limit, 50))
            .ToListAsync();

        return records
            .Select(r => DeserializeReport(r.ReportJson))
            .Where(r => r is not null)
            .Cast<AnalysisReport>()
            .ToList();
    }

    private static AnalysisReport? DeserializeReport(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<AnalysisReport>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }
}
