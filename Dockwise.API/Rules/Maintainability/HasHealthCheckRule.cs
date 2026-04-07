using Dockwise.API.Models;

namespace Dockwise.API.Rules.Maintainability;

/// <summary>
/// MAINT001 — Dockerfile should include a HEALTHCHECK instruction.
/// Without HEALTHCHECK, Docker and orchestrators (Kubernetes, ECS) have no way to know if the container is actually serving traffic correctly.
/// They know only whether the process is running and a crashed internal state that keeps the process alive will not be detected.
/// </summary>
public class HasHealthcheckRule : IRuleCheck
{
    public string RuleId         => "MAINT001";
    public string Title          => "No HEALTHCHECK defined";
    public RuleCategory Category => RuleCategory.Maintainability;
    public Severity Severity     => Severity.Info;

    public IEnumerable<RuleViolation> Evaluate(List<DockerfileInstruction> instructions)
    {
        var realInstructions = instructions
            .Where(i => !i.IsComment && !i.IsBlank)
            .ToList();

        if (!realInstructions.Any())
            yield break;

        var hasHealthcheck = realInstructions.Any(i => i.IsInstruction("HEALTHCHECK"));

        if (!hasHealthcheck)
        {
            yield return new RuleViolation
            {
                RuleId     = RuleId,
                Title      = Title,
                Category   = Category,
                Severity   = Severity,
                LineNumber = -1,
                Message    = "No HEALTHCHECK instruction found. Without it, Docker reports your container as healthy " +
                             "as long as the process is running, even if the application is unresponsive.",
                Suggestion = "Add a HEALTHCHECK appropriate for your application. Examples:\n\n" +
                             "  # HTTP service:\n" +
                             "  HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \\\n" +
                             "    CMD curl -f http://localhost:8080/health || exit 1\n\n" +
                             "  # TCP check:\n" +
                             "  HEALTHCHECK --interval=30s CMD nc -z localhost 5432 || exit 1",
            };
        }
    }
}