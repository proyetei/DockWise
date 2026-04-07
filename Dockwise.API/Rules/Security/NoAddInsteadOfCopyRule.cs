using Dockwise.API.Models;

namespace Dockwise.API.Rules.Security;

/// <summary>
/// SEC004 — Use COPY instead of ADD for local files.
/// ADD has two extra behaviours beyond COPY:
///   1. It can fetch remote URLs — a future URL compromise could inject malicious content
///   2. It automatically unpacks tar archives — can be surprising and dangerous
/// COPY is explicit and safe. ADD is only justified for its tar-unpacking
/// behaviour, and even then a RUN tar xzf is clearer.
/// </summary>
public class NoAddInsteadOfCopyRule : IRuleCheck
{
    public string RuleId         => "SEC004";
    public string Title          => "ADD used instead of COPY";
    public RuleCategory Category => RuleCategory.Security;
    public Severity Severity     => Severity.Warning;

    public IEnumerable<RuleViolation> Evaluate(List<DockerfileInstruction> instructions)
    {
        foreach (var instr in instructions.Where(i => i.IsInstruction("ADD")))
        {
            var args = instr.Arguments.Trim();

            // ADD is legitimate when the source is a tar archive being unpacked
            // (the only Docker-blessed use case for ADD over COPY)
            var isTarUnpack = args.Contains(".tar", StringComparison.OrdinalIgnoreCase)
                           || args.Contains(".tgz", StringComparison.OrdinalIgnoreCase)
                           || args.Contains(".tar.gz", StringComparison.OrdinalIgnoreCase)
                           || args.Contains(".tar.bz2", StringComparison.OrdinalIgnoreCase)
                           || args.Contains(".tar.xz", StringComparison.OrdinalIgnoreCase);

            // ADD is also used for remote URLs — flag that too
            var isRemoteUrl = args.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                           || args.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

            if (isRemoteUrl)
            {
                yield return new RuleViolation
                {
                    RuleId        = RuleId,
                    Title         = Title,
                    Category      = Category,
                    Severity      = Severity.Critical,
                    LineNumber    = instr.LineNumber,
                    OffendingText = instr.RawText,
                    Message       = "ADD is fetching a remote URL. This is a security risk — if the URL is compromised, " +
                                    "your image silently changes. Remote content is also not cached reliably.",
                    Suggestion    = "Use RUN curl or RUN wget with explicit checksum verification instead:\n" +
                                    "  RUN curl -fsSL https://example.com/file.tar.gz -o file.tar.gz \\\n" +
                                    "   && echo \"<expected-sha256>  file.tar.gz\" | sha256sum -c -",
                };
            }
            else if (!isTarUnpack)
            {
                yield return new RuleViolation
                {
                    RuleId        = RuleId,
                    Title         = Title,
                    Category      = Category,
                    Severity      = Severity,
                    LineNumber    = instr.LineNumber,
                    OffendingText = instr.RawText,
                    Message       = "ADD is used for local files where COPY is safer and more explicit. " +
                                    "ADD can unpack archives and fetch URLs unexpectedly.",
                    Suggestion    = $"Replace with COPY: {instr.RawText.Replace("ADD ", "COPY ")}",
                };
            }
            // If it IS a tar unpack — ADD is legitimate, no violation
        }
    }
}