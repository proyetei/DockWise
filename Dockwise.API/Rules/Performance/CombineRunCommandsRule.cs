using Dockwise.API.Models;

namespace Dockwise.API.Rules.Performance;

/// <summary>
/// PERF002 — Consecutive RUN instructions should be combined with &amp;&amp;.
///
/// Each RUN instruction creates a new layer. Multiple consecutive RUN commands
/// that could logically be one command create unnecessary layers, inflating
/// image size and slowing down pulls.
///
///   WRONG (3 layers):
///     RUN apt-get update
///     RUN apt-get install -y curl
///     RUN apt-get clean
///
///   CORRECT (1 layer):
///     RUN apt-get update \
///      &amp;&amp; apt-get install -y curl \
///      &amp;&amp; rm -rf /var/lib/apt/lists/*
///
/// We only flag runs of 3+ consecutive RUN instructions to avoid flagging
/// intentionally separated commands (e.g. one RUN to install, one to configure).
/// </summary>
public class CombineRunCommandsRule : IRuleCheck
{
    public string RuleId         => "PERF002";
    public string Title          => "Consecutive RUN instructions create unnecessary layers";
    public RuleCategory Category => RuleCategory.Performance;
    public Severity Severity     => Severity.Warning;

    private const int ConsecutiveRunThreshold = 3;

    public IEnumerable<RuleViolation> Evaluate(List<DockerfileInstruction> instructions)
    {
        var realInstructions = instructions
            .Where(i => !i.IsComment && !i.IsBlank)
            .OrderBy(i => i.LineNumber)
            .ToList();

        var runRun = new List<DockerfileInstruction>();

        foreach (var instr in realInstructions)
        {
            if (instr.IsInstruction("RUN"))
            {
                runRun.Add(instr);
            }
            else
            {
                if (runRun.Count >= ConsecutiveRunThreshold)
                    yield return BuildViolation(runRun);

                runRun.Clear();
            }
        }

        // Check the tail of the file
        if (runRun.Count >= ConsecutiveRunThreshold)
            yield return BuildViolation(runRun);
    }

    private RuleViolation BuildViolation(List<DockerfileInstruction> runBlock) =>
        new()
        {
            RuleId        = RuleId,
            Title         = Title,
            Category      = Category,
            Severity      = Severity,
            LineNumber    = runBlock[0].LineNumber,
            OffendingText = runBlock[0].RawText,
            Message       = $"{runBlock.Count} consecutive RUN instructions found starting at line {runBlock[0].LineNumber} " +
                            $"(lines {runBlock[0].LineNumber}–{runBlock[^1].LineNumber}). " +
                            "Each RUN creates a separate image layer, increasing image size unnecessarily.",
            Suggestion    = "Combine related RUN commands into a single instruction using && and \\ for readability:\n" +
                            "  RUN apt-get update \\\n" +
                            "   && apt-get install -y curl wget \\\n" +
                            "   && rm -rf /var/lib/apt/lists/*",
        };
}