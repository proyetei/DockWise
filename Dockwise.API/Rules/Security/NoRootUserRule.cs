using Dockwise.API.Models;

namespace Dockwise.API.Rules.Security;

/// <summary>
/// SEC002 — Container must not run as root.
/// If there is no USER instruction (or USER is explicitly set to root/0),
/// the container process runs as root — a container escape gives an attacker
/// root on the host.
/// </summary>
public class NoRootUserRule : IRuleCheck
{
    public string RuleId         => "SEC002";
    public string Title          => "Container runs as root";
    public RuleCategory Category => RuleCategory.Security;
    public Severity Severity     => Severity.Critical;

    private static readonly HashSet<string> RootIdentifiers =
        new(StringComparer.OrdinalIgnoreCase) { "root", "0" };

    public IEnumerable<RuleViolation> Evaluate(List<DockerfileInstruction> instructions)
    {
        var realInstructions = instructions
            .Where(i => !i.IsComment && !i.IsBlank)
            .ToList();

        if (!realInstructions.Any())
            yield break;

        var userInstructions = realInstructions
            .Where(i => i.IsInstruction("USER"))
            .ToList();

        // Case 1: No USER instruction at all
        if (!userInstructions.Any())
        {
            yield return new RuleViolation
            {
                RuleId        = RuleId,
                Title         = Title,
                Category      = Category,
                Severity      = Severity,
                LineNumber    = -1,
                Message       = "No USER instruction found — the container will run as root by default.",
                Suggestion    = "Add a non-root user before the final CMD/ENTRYPOINT:\n" +
                                "  RUN addgroup --system appgroup && adduser --system --ingroup appgroup appuser\n" +
                                "  USER appuser",
            };
            yield break;
        }

        // Case 2: Last USER instruction explicitly sets root
        // (we check the last one because that's the effective user at runtime)
        var lastUser = userInstructions.Last();
        var userArg  = lastUser.Arguments.Trim();

        // USER can be "user", "user:group", or "uid:gid"
        var userPart = userArg.Split(':')[0].Trim();

        if (RootIdentifiers.Contains(userPart))
        {
            yield return new RuleViolation
            {
                RuleId        = RuleId,
                Title         = Title,
                Category      = Category,
                Severity      = Severity,
                LineNumber    = lastUser.LineNumber,
                OffendingText = lastUser.RawText,
                Message       = $"USER is explicitly set to '{userArg}' — the container runs as root.",
                Suggestion    = "Switch to a non-root user. If you need elevated permissions during build, " +
                                "set USER root only for that RUN block, then switch back before CMD/ENTRYPOINT.",
            };
        }
    }
}