namespace Dockwise.API.Models;

/// <summary>
/// Per-category scoring breakdown with violation counts.
/// Returned in AnalysisReport for the frontend to display category cards.
/// </summary>
public class CategoryScore
{
    public string Category { get; init; } = string.Empty;
    public int Score { get; init; }
    public int PassCount { get; init; }
    public int ViolationCount { get; init; }
}