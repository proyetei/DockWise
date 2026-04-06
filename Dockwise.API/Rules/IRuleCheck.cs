using Dockwise.API.Models;

namespace Dockwise.API.Rules;

/// <summary>
/// Every lint rule implements this interface.
/// Rules are stateless. Evaluate() receives the full parsed instruction list and returns whatever violations it finds. Rules never modify state.
/// Registration: rules are registered in DI as IEnumerable&lt;IRuleCheck&gt; so the engine just iterates them without knowing what's registered.
/// Adding a new rule = drop in a new class + one DI registration line.
/// </summary>
public interface IRuleCheck
{
    /// <summary>
    /// Stable identifier used in violation output and frontend deep-links.
    /// Format: {CATEGORY_PREFIX}{3-digit-number}, e.g. "SEC001", "PERF003".
    /// </summary>
    string RuleId { get; }

    /// <summary>
    /// Short display name for the rule, e.g. "Unpinned base image".
    /// </summary>
    string Title { get; }

    RuleCategory Category { get; }

    Severity Severity { get; }

    /// <summary>
    /// Evaluates the parsed instructions and returns all violations found.
    /// Returns an empty enumerable (not null) if the Dockerfile passes this rule.
    /// </summary>
    IEnumerable<RuleViolation> Evaluate(List<DockerfileInstruction> instructions);
}