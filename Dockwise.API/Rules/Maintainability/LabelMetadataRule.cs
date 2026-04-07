using Dockwise.API.Models;

namespace Dockwise.API.Rules.Maintainability;

/// <summary>
/// MAINT003 — Images should have LABEL metadata.
/// Labels are searchable, show up in docker inspect, and help with
/// image management in registries.
/// </summary>
public class LabelMetadataRule : IRuleCheck
{
    public string RuleId         => "MAINT003";
    public string Title          => "No LABEL metadata defined";
    public RuleCategory Category => RuleCategory.Maintainability;
    public Severity Severity     => Severity.Info;

    public IEnumerable<RuleViolation> Evaluate(List<DockerfileInstruction> instructions)
    {
        var realInstructions = instructions.Where(i => !i.IsComment && !i.IsBlank).ToList();

        if (!realInstructions.Any())
            yield break;

        var hasLabel = realInstructions.Any(i => i.IsInstruction("LABEL"));

        if (!hasLabel)
        {
            yield return new RuleViolation
            {
                RuleId     = RuleId,
                Title      = Title,
                Category   = Category,
                Severity   = Severity,
                LineNumber = -1,
                Message    = "No LABEL instructions found. Labels help with image discovery, " +
                             "automated tooling, and tracking image ownership.",
                Suggestion = "Add OCI-standard labels near the top of your Dockerfile:\n" +
                             "  LABEL org.opencontainers.image.title=\"My App\" \\\n" +
                             "        org.opencontainers.image.description=\"Short description\" \\\n" +
                             "        org.opencontainers.image.version=\"1.0.0\" \\\n" +
                             "        org.opencontainers.image.authors=\"team@example.com\" \\\n" +
                             "        org.opencontainers.image.source=\"https://github.com/org/repo\"",
            };
        }
    }
}

/// <summary>
/// MAINT004 — CMD or ENTRYPOINT should be defined.
/// Without either, Docker falls back to the base image's default which may be a shell, a no-op, or something unexpected.
/// </summary>
public class HasEntrypointOrCmdRule : IRuleCheck
{
    public string RuleId         => "MAINT004";
    public string Title          => "No CMD or ENTRYPOINT defined";
    public RuleCategory Category => RuleCategory.Maintainability;
    public Severity Severity     => Severity.Warning;

    public IEnumerable<RuleViolation> Evaluate(List<DockerfileInstruction> instructions)
    {
        var realInstructions = instructions.Where(i => !i.IsComment && !i.IsBlank).ToList();

        if (!realInstructions.Any())
            yield break;

        // Only check the final stage — intermediate stages don't need CMD/ENTRYPOINT
        var lastStageIndex = realInstructions
            .Where(i => i.IsInstruction("FROM"))
            .Max(i => i.StageIndex);

        var finalStage = realInstructions.Where(i => i.StageIndex == lastStageIndex).ToList();

        var hasCmd         = finalStage.Any(i => i.IsInstruction("CMD"));
        var hasEntrypoint  = finalStage.Any(i => i.IsInstruction("ENTRYPOINT"));

        if (!hasCmd && !hasEntrypoint)
        {
            yield return new RuleViolation
            {
                RuleId     = RuleId,
                Title      = Title,
                Category   = Category,
                Severity   = Severity,
                LineNumber = -1,
                Message    = "The final stage has no CMD or ENTRYPOINT. Docker will use the base image's default, " +
                             "which may be an interactive shell or undefined.",
                Suggestion = "Add a CMD or ENTRYPOINT to explicitly define how the container starts:\n\n" +
                             "  # Exec form (preferred — no shell signal handling issues):\n" +
                             "  CMD [\"node\", \"dist/index.js\"]\n\n" +
                             "  # Or with ENTRYPOINT for fixed command + overrideable args:\n" +
                             "  ENTRYPOINT [\"dotnet\", \"MyApp.dll\"]\n" +
                             "  CMD [\"--environment\", \"Production\"]",
            };
        }
    }
}

/// <summary>
/// MAINT005 — MAINTAINER instruction is deprecated since Docker 1.13 (2017).
/// Use LABEL org.opencontainers.image.authors instead.
/// </summary>
public class DeprecatedMaintainerRule : IRuleCheck
{
    public string RuleId         => "MAINT005";
    public string Title          => "Deprecated MAINTAINER instruction";
    public RuleCategory Category => RuleCategory.Maintainability;
    public Severity Severity     => Severity.Info;

    public IEnumerable<RuleViolation> Evaluate(List<DockerfileInstruction> instructions)
    {
        foreach (var instr in instructions.Where(i => i.IsInstruction("MAINTAINER")))
        {
            yield return new RuleViolation
            {
                RuleId        = RuleId,
                Title         = Title,
                Category      = Category,
                Severity      = Severity,
                LineNumber    = instr.LineNumber,
                OffendingText = instr.RawText,
                Message       = "MAINTAINER is deprecated since Docker 1.13 and may be removed in a future version.",
                Suggestion    = $"Replace with a LABEL:\n" +
                                $"  LABEL org.opencontainers.image.authors=\"{instr.Arguments}\"",
            };
        }
    }
}