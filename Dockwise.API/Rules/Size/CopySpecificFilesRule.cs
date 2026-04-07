using Dockwise.API.Models;

namespace Dockwise.API.Rules.Size;

/// <summary>
/// SIZE003 — Avoid copying everything with COPY . .
///
/// Without a .dockerignore file, COPY . . copies everything in the build context —
/// node_modules, .git, .env files, test fixtures, IDE configs, etc.
/// This inflates the image and can accidentally include secrets.
///
/// This is an Info-level rule because the user may have a .dockerignore
/// (we can't detect it from the Dockerfile alone), but it's worth flagging
/// to ensure they've considered it.
/// </summary>
public class CopySpecificFilesRule : IRuleCheck
{
    public string RuleId         => "SIZE003";
    public string Title          => "COPY . . may include unnecessary files";
    public RuleCategory Category => RuleCategory.Size;
    public Severity Severity     => Severity.Info;

    // These broad patterns copy the entire context
    private static readonly string[] BroadCopyPatterns = { ". .", "./ .", ". ./", "./ ./" };

    public IEnumerable<RuleViolation> Evaluate(List<DockerfileInstruction> instructions)
    {
        var broadCopies = instructions
            .Where(i => i.IsInstruction("COPY") && IsBroadCopy(i.Arguments))
            .ToList();

        if (!broadCopies.Any())
            yield break;

        // Only flag once per stage — if the same stage has multiple broad COPYs,
        // one violation is enough
        var flaggedStages = new HashSet<int>();

        foreach (var instr in broadCopies)
        {
            if (!flaggedStages.Add(instr.StageIndex))
                continue;

            yield return new RuleViolation
            {
                RuleId        = RuleId,
                Title         = Title,
                Category      = Category,
                Severity      = Severity,
                LineNumber    = instr.LineNumber,
                OffendingText = instr.RawText,
                Message       = "'COPY . .' copies your entire build context into the image. Without a .dockerignore, " +
                                "this includes node_modules, .git history, .env files, test data, and IDE configs — " +
                                "bloating the image and risking accidental secret exposure.",
                Suggestion    = "Create a .dockerignore file in your project root to exclude unnecessary files:\n" +
                                "  node_modules/\n" +
                                "  .git/\n" +
                                "  .env\n" +
                                "  *.log\n" +
                                "  dist/\n" +
                                "  coverage/\n" +
                                "  .DS_Store\n\n" +
                                "Or be explicit about what to copy:\n" +
                                "  COPY src/ ./src/\n" +
                                "  COPY public/ ./public/",
            };
        }
    }

    private static bool IsBroadCopy(string arguments)
    {
        var trimmed = arguments.Trim();
        return BroadCopyPatterns.Any(p =>
            trimmed.Equals(p, StringComparison.OrdinalIgnoreCase));
    }
}