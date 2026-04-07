using Dockwise.API.Models;

namespace Dockwise.API.Rules.Security;

/// <summary>
/// SEC001 — Base image must be pinned to a specific tag or digest.
/// "FROM node:latest" or "FROM node" are both unpinned — a future
/// rebuild could pull a different image and break or compromise your build.
/// </summary>
public class PinnedBaseImageRule : IRuleCheck
{
    public string RuleId   => "SEC001";
    public string Title    => "Unpinned base image";
    public RuleCategory Category => RuleCategory.Security;
    public Severity Severity     => Severity.Critical;

    // These tags are explicitly unsafe — they change without notice
    private static readonly HashSet<string> UnpinnedTags =
        new(StringComparer.OrdinalIgnoreCase) { "latest", "stable", "edge", "current", "lts" };

    public IEnumerable<RuleViolation> Evaluate(List<DockerfileInstruction> instructions)
    {
        foreach (var instr in instructions.Where(i => i.IsInstruction("FROM")))
        {
            var image = instr.BaseImage ?? string.Empty;

            // Skip scratch — it's intentionally tag-free
            if (image.Equals("scratch", StringComparison.OrdinalIgnoreCase))
                continue;

            // Pinned by digest: node@sha256:abc123... — fully safe
            if (image.Contains('@'))
                continue;

            // Check for a tag
            var colonIndex = image.LastIndexOf(':');
            if (colonIndex == -1)
            {
                // No tag at all — implicitly pulls latest
                yield return Violation(instr,
                    $"'{image}' has no tag — Docker will pull ':latest' which can change between builds.",
                    $"Pin the image to a specific version: FROM {image}:20-alpine or use a digest: FROM {image}@sha256:...");
                continue;
            }

            var tag = image[(colonIndex + 1)..];
            if (UnpinnedTags.Contains(tag))
            {
                yield return Violation(instr,
                    $"'{image}' uses the '{tag}' tag which is mutable — the image content can change between builds silently.",
                    $"Replace '{tag}' with a specific version tag or digest. Example: FROM {image[..colonIndex]}:20.11-alpine");
            }
        }
    }

    private RuleViolation Violation(DockerfileInstruction instr, string message, string suggestion) =>
        new()
        {
            RuleId        = RuleId,
            Title         = Title,
            Category      = Category,
            Severity      = Severity,
            LineNumber    = instr.LineNumber,
            OffendingText = instr.RawText,
            Message       = message,
            Suggestion    = suggestion,
        };
}