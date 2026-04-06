namespace Dockwise.API.Models;

public enum Severity
{
    /// <summary>
    /// Security risk or cache-busting issue which must be fixed before shipping.
    /// Heavily penalises the score.
    /// </summary>
    Critical = 3,

    /// <summary>
    /// Suboptimal practice that meaningfully impacts build time, image size, or safety.
    /// Moderately penalises the score.
    /// </summary>
    Warning = 2,

    /// <summary>
    /// Minor improvement, no immediate risk but good hygiene.
    /// Lightly penalises the score.
    /// </summary>
    Info = 1,
}

public enum RuleCategory
{
    Security,
    Performance,
    Size,
    Maintainability,
}

/// <summary>
/// A single finding produced by a rule against a Dockerfile.
/// </summary>
public class RuleViolation
{
    /// <summary>
    /// Rule identifier e.g. "SEC001", "PERF002".
    /// Stable across versions so the frontend can link to documentation.
    /// </summary>
    public string RuleId { get; init; } = string.Empty;

    /// <summary>
    /// Short human-readable rule name e.g. "Unpinned base image".
    /// </summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>
    /// Full explanation of what's wrong and why it matters.
    /// </summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>
    /// Concrete fix suggestion shown directly in the UI.
    /// Should be actionable: "Change FROM node:latest to FROM node:20-alpine".
    /// </summary>
    public string Suggestion { get; init; } = string.Empty;

    /// <summary>
    /// 1-based line number where the violation was found.
    /// -1 if the violation is file-level (e.g. missing HEALTHCHECK).
    /// </summary>
    public int LineNumber { get; init; } = -1;

    /// <summary>
    /// The raw Dockerfile text of the offending instruction.
    /// Null for file-level violations.
    /// </summary>
    public string? OffendingText { get; init; }

    public Severity Severity { get; init; }

    public RuleCategory Category { get; init; }
}