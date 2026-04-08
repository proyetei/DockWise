namespace Dockwise.API.Models;

/// <summary>
/// Per-category scores, each 0–100.
/// </summary>
public class ScoreBreakdown
{
    public int Security       { get; init; }
    public int Performance    { get; init; }
    public int Size           { get; init; }
    public int Maintainability { get; init; }
}

/// <summary>
/// Summary counts across all violations.
/// </summary>
public class ViolationSummary
{
    public int Total    { get; init; }
    public int Critical { get; init; }
    public int Warning  { get; init; }
    public int Info     { get; init; }
}

/// <summary>
/// The full response returned by POST /api/analysis.
/// </summary>
public class AnalysisReport
{
    /// <summary>
    /// Unique ID for this analysis used to retrieve it later via GET /api/analysis/{id}.
    /// </summary>
    public Guid Id { get; init; }

    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    /// <summary>
    /// Overall weighted score 0–100.
    /// Security 40% · Performance 30% · Size 20% · Maintainability 10%
    /// </summary>
    public int OverallScore { get; init; }

    /// <summary>
    /// Letter grade derived from OverallScore.
    /// A = 90+, B = 75+, C = 60+, D = 40+, F = below 40
    /// </summary>
    public string Grade { get; init; } = string.Empty;

    public ScoreBreakdown ScoreBreakdown { get; init; } = new();

    public ViolationSummary ViolationSummary { get; init; } = new();

    /// <summary>
    /// All violations ordered by severity (Critical first), then by line number.
    /// </summary>
    public List<RuleViolation> Violations { get; init; } = new();

    /// <summary>
    /// Per-category scores with pass/violation counts.
    /// </summary>
    public List<CategoryScore> CategoryScores { get; init; } = new();

    /// <summary>
    /// The parsed instructions returned so the frontend can render
    /// an annotated view of the Dockerfile with violations highlighted inline.
    /// </summary>
    public List<DockerfileInstruction> ParsedInstructions { get; init; } = new();

    /// <summary>
    /// Whether the Dockerfile uses multi-stage builds.
    /// </summary>
    public bool IsMultiStage { get; init; }

    /// <summary>
    /// Number of FROM instructions (= number of stages).
    /// </summary>
    public int StageCount { get; init; }
}