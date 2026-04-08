using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Dockwise.API.Data.Entities;

/// <summary>
/// PostgreSQL row representing a completed Dockerfile analysis.
/// The full AnalysisReport is stored as JSONB in ReportJson so we
/// never need to reconstruct it from normalized tables.
/// </summary>
[Table("analysis_records")]
public class AnalysisRecord
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    /// <summary>
    /// Browser session ID from localStorage which ties analyses to a browser
    /// without requiring user accounts.
    /// </summary>
    [Column("session_id")]
    [MaxLength(64)]
    public string? SessionId { get; set; }

    [Column("dockerfile_raw")]
    public string DockerfileRaw { get; set; } = string.Empty;

    [Column("overall_score")]
    public int OverallScore { get; set; }

    [Column("score_security")]
    public int ScoreSecurity { get; set; }

    [Column("score_perf")]
    public int ScorePerf { get; set; }

    [Column("score_size")]
    public int ScoreSize { get; set; }

    [Column("score_maint")]
    public int ScoreMaint { get; set; }

    [Column("violation_count")]
    public int ViolationCount { get; set; }

    [Column("grade")]
    [MaxLength(2)]
    public string Grade { get; set; } = string.Empty;

    /// <summary>
    /// Full serialized AnalysisReport stored as JSONB.
    /// Allows retrieving a past analysis without re-running the engine.
    /// </summary>
    [Column("report_json", TypeName = "jsonb")]
    public string ReportJson { get; set; } = string.Empty;

    /// <summary>
    /// Authenticated user who submitted this analysis. Null for anonymous sessions.
    /// </summary>
    [Column("user_id")]
    public Guid? UserId { get; set; }

    public User? User { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}