using Dockwise.API.Models;

namespace Dockwise.API.Rules.Maintainability;

/// <summary>
/// MAINT002 — A WORKDIR instruction should be set before COPY/RUN/CMD.
///
/// Without WORKDIR, files copied into the container land in the root (/)
/// directory, mixing your application files with system files. This makes
/// images harder to inspect, debug, and reason about.
/// WORKDIR also creates the directory if it doesn't exist.
/// </summary>
public class HasWorkdirRule : IRuleCheck
{
    public string RuleId         => "MAINT002";
    public string Title          => "No WORKDIR set — files written to /";
    public RuleCategory Category => RuleCategory.Maintainability;
    public Severity Severity     => Severity.Warning;

    public IEnumerable<RuleViolation> Evaluate(List<DockerfileInstruction> instructions)
    {
        var realInstructions = instructions
            .Where(i => !i.IsComment && !i.IsBlank)
            .ToList();

        if (!realInstructions.Any())
            yield break;

        // Check per stage — each stage should have its own WORKDIR
        var stages = realInstructions
            .GroupBy(i => i.StageIndex)
            .Where(g => g.Key >= 0);

        foreach (var stage in stages)
        {
            var stageList = stage.OrderBy(i => i.LineNumber).ToList();

            // Only flag if there are COPY/RUN/CMD instructions in this stage
            var hasCopyOrRun = stageList.Any(i =>
                i.IsInstruction("COPY") ||
                i.IsInstruction("RUN")  ||
                i.IsInstruction("CMD")  ||
                i.IsInstruction("ENTRYPOINT"));

            if (!hasCopyOrRun)
                continue;

            var hasWorkdir = stageList.Any(i => i.IsInstruction("WORKDIR"));

            if (!hasWorkdir)
            {
                var fromInstr = stageList.First(i => i.IsInstruction("FROM"));

                yield return new RuleViolation
                {
                    RuleId        = RuleId,
                    Title         = Title,
                    Category      = Category,
                    Severity      = Severity,
                    LineNumber    = fromInstr.LineNumber,
                    OffendingText = fromInstr.RawText,
                    Message       = $"Stage {fromInstr.StageIndex} (starting at line {fromInstr.LineNumber}) has no WORKDIR. " +
                                    "Files will be copied to and commands will run from the root (/) directory.",
                    Suggestion    = "Add a WORKDIR instruction before your first COPY or RUN:\n" +
                                    "  WORKDIR /app\n\n" +
                                    "Use a meaningful path like /app, /srv, or /usr/src/app. " +
                                    "WORKDIR creates the directory if it doesn't exist.",
                };
            }
        }
    }
}