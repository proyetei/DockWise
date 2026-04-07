using Dockwise.API.Models;

namespace Dockwise.API.Rules.Size;

/// <summary>
/// SIZE002 — Package manager caches must be cleaned in the same RUN layer.
///
/// apt-get, apk, yum/dnf all leave behind cache files after installing packages.
/// These caches can add tens of MB to an image. Crucially, the cleanup MUST
/// happen in the same RUN instruction as the install — cleaning in a separate
/// RUN layer does not remove bytes from the image because the cache is
/// already baked into the layer above.
/// </summary>
public class CleanPackageCacheRule : IRuleCheck
{
    public string RuleId         => "SIZE002";
    public string Title          => "Package cache not cleaned in same RUN layer";
    public RuleCategory Category => RuleCategory.Size;
    public Severity Severity     => Severity.Warning;

    private static readonly (string InstallPattern, string CleanPattern, string PackageManager, string FixExample)[] Rules =
    {
        (
            "apt-get install",
            "rm -rf /var/lib/apt/lists",
            "apt-get",
            "RUN apt-get update \\\n" +
            "   && apt-get install -y --no-install-recommends curl wget \\\n" +
            "   && rm -rf /var/lib/apt/lists/*"
        ),
        (
            "apt install",
            "rm -rf /var/lib/apt/lists",
            "apt",
            "RUN apt update \\\n" +
            "   && apt install -y --no-install-recommends curl wget \\\n" +
            "   && rm -rf /var/lib/apt/lists/*"
        ),
        (
            "apk add",
            "--no-cache",    // apk --no-cache avoids writing a cache at all
            "apk",
            "RUN apk add --no-cache curl wget"
        ),
        (
            "yum install",
            "yum clean all",
            "yum",
            "RUN yum install -y curl wget \\\n" +
            "   && yum clean all \\\n" +
            "   && rm -rf /var/cache/yum"
        ),
        (
            "dnf install",
            "dnf clean all",
            "dnf",
            "RUN dnf install -y curl wget \\\n" +
            "   && dnf clean all"
        ),
    };

    public IEnumerable<RuleViolation> Evaluate(List<DockerfileInstruction> instructions)
    {
        foreach (var instr in instructions.Where(i => i.IsInstruction("RUN")))
        {
            var args = instr.Arguments;

            foreach (var (installPattern, cleanPattern, pm, fix) in Rules)
            {
                if (!args.Contains(installPattern, StringComparison.OrdinalIgnoreCase))
                    continue;

                // apk special case: --no-cache flag means no cache is written — no cleanup needed
                if (pm == "apk" && args.Contains("--no-cache", StringComparison.OrdinalIgnoreCase))
                    break;

                if (args.Contains(cleanPattern, StringComparison.OrdinalIgnoreCase))
                    break; // Cache is cleaned — no violation

                yield return new RuleViolation
                {
                    RuleId        = RuleId,
                    Title         = Title,
                    Category      = Category,
                    Severity      = Severity,
                    LineNumber    = instr.LineNumber,
                    OffendingText = instr.RawText,
                    Message       = $"'{pm}' installs packages but does not clean the package cache in the same RUN instruction. " +
                                    "Package caches can add 50–200MB. Cleaning in a separate RUN does NOT help — " +
                                    "the cache is already baked into the layer.",
                    Suggestion    = $"Clean the cache in the same RUN:\n{fix}",
                };

                break; // One violation per RUN
            }
        }
    }
}