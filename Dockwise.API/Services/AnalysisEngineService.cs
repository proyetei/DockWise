using Dockwise.API.Models;
using Dockwise.API.Rules;

namespace Dockwise.API.Services;

public interface IAnalysisEngineService
{
    AnalysisReport Analyze(string rawDockerfile);
}

public class AnalysisEngineService : IAnalysisEngineService
{
    private readonly IDockerfileParserService _parser;
    private readonly IEnumerable<IRuleCheck>  _rules;

    // Scoring weights per category, must sum to 1.0
    private static readonly Dictionary<RuleCategory, double> CategoryWeights = new()
    {
        [RuleCategory.Security]        = 0.40,
        [RuleCategory.Performance]     = 0.30,
        [RuleCategory.Size]            = 0.20,
        [RuleCategory.Maintainability] = 0.10,
    };

    // How many points each severity level deducts from a category score (0–100)
    private static readonly Dictionary<Severity, int> SeverityPenalties = new()
    {
        [Severity.Critical] = 25,
        [Severity.Warning]  = 10,
        [Severity.Info]     =  3,
    };

    public AnalysisEngineService(
        IDockerfileParserService parser,
        IEnumerable<IRuleCheck> rules)
    {
        _parser = parser;
        _rules  = rules;
    }

    public AnalysisReport Analyze(string rawDockerfile)
    {
        // ── 1. Parse ────────────────────────────────────────────────────────
        var instructions = _parser.Parse(rawDockerfile);

        // ── 2. Run all rules ────────────────────────────────────────────────
        var violations = _rules
            .SelectMany(rule => rule.Evaluate(instructions))
            .OrderBy(v => v.Severity == Severity.Critical ? 0 :
                          v.Severity == Severity.Warning   ? 1 : 2)
            .ThenBy(v => v.LineNumber == -1 ? int.MaxValue : v.LineNumber)
            .ToList();

        // ── 3. Score per category ───────────────────────────────────────────
        var scoreBreakdown = CalculateScores(violations);

        // ── 4. Weighted overall score ───────────────────────────────────────
        var overallScore = (int)Math.Round(
            CategoryWeights.Sum(kv => kv.Value * GetCategoryScore(scoreBreakdown, kv.Key)));

        var grade = ScoreToGrade(overallScore);

        // ── 5. Summary counts ───────────────────────────────────────────────
        var summary = new ViolationSummary
        {
            Total    = violations.Count,
            Critical = violations.Count(v => v.Severity == Severity.Critical),
            Warning  = violations.Count(v => v.Severity == Severity.Warning),
            Info     = violations.Count(v => v.Severity == Severity.Info),
        };

        // ── 6. Dockerfile metadata ──────────────────────────────────────────
        var fromInstructions = instructions.Where(i => i.IsInstruction("FROM")).ToList();
        var stageCount       = fromInstructions.Count;
        var isMultiStage     = stageCount > 1;

        // ── 7. Category scores with counts ──────────────────────────────────
        var categoryScores = new List<CategoryScore>
        {
            new()
            {
                Category = "Security",
                Score = scoreBreakdown.Security,
                PassCount = CountPasses(RuleCategory.Security, violations),
                ViolationCount = violations.Count(v => v.Category == RuleCategory.Security)
            },
            new()
            {
                Category = "Performance",
                Score = scoreBreakdown.Performance,
                PassCount = CountPasses(RuleCategory.Performance, violations),
                ViolationCount = violations.Count(v => v.Category == RuleCategory.Performance)
            },
            new()
            {
                Category = "Size",
                Score = scoreBreakdown.Size,
                PassCount = CountPasses(RuleCategory.Size, violations),
                ViolationCount = violations.Count(v => v.Category == RuleCategory.Size)
            },
            new()
            {
                Category = "Maintainability",
                Score = scoreBreakdown.Maintainability,
                PassCount = CountPasses(RuleCategory.Maintainability, violations),
                ViolationCount = violations.Count(v => v.Category == RuleCategory.Maintainability)
            },
        };


        return new AnalysisReport
        {
            Id                  = Guid.NewGuid(),
            CreatedAt           = DateTime.UtcNow,
            OverallScore        = overallScore,
            Grade               = grade,
            ScoreBreakdown      = scoreBreakdown,
            ViolationSummary    = summary,
            CategoryScores      = categoryScores,
            Violations          = violations,
            ParsedInstructions  = instructions,
            IsMultiStage        = isMultiStage,
            StageCount          = stageCount,
        };
    }

    // -----------------------------------------------------------------------
    // Scoring
    // -----------------------------------------------------------------------

    private static ScoreBreakdown CalculateScores(List<RuleViolation> violations)
    {
        return new ScoreBreakdown
        {
            Security        = CalculateCategoryScore(violations, RuleCategory.Security),
            Performance     = CalculateCategoryScore(violations, RuleCategory.Performance),
            Size            = CalculateCategoryScore(violations, RuleCategory.Size),
            Maintainability = CalculateCategoryScore(violations, RuleCategory.Maintainability),
        };
    }

    private static int CalculateCategoryScore(List<RuleViolation> violations, RuleCategory category)
    {
        var categoryViolations = violations.Where(v => v.Category == category).ToList();
        if (!categoryViolations.Any()) return 100;

        var totalPenalty = categoryViolations.Sum(v => SeverityPenalties[v.Severity]);
        return Math.Max(0, 100 - totalPenalty);
    }

    private static double GetCategoryScore(ScoreBreakdown breakdown, RuleCategory category) =>
        category switch
        {
            RuleCategory.Security        => breakdown.Security,
            RuleCategory.Performance     => breakdown.Performance,
            RuleCategory.Size            => breakdown.Size,
            RuleCategory.Maintainability => breakdown.Maintainability,
            _                            => 0,
        };

    private static string ScoreToGrade(int score) => score switch
    {
        >= 90 => "A",
        >= 75 => "B",
        >= 60 => "C",
        >= 40 => "D",
        _     => "F",
    };


    private static int CountPasses(RuleCategory category, List<RuleViolation> violations)
    {
        return 15 - violations.Count(v => v.Category == category);
    }

}