using Dockwise.API.Models;

namespace Dockwise.API.Rules.Size;

/// <summary>
/// SIZE001 — Full OS base images should be replaced with Alpine or slim variants.
///
/// Full distro images (ubuntu, debian, centos) include hundreds of packages
/// that containerised apps never use. Alpine Linux is ~5MB vs ~70–120MB
/// for a full Debian/Ubuntu image.
///
/// This is an Info-level rule because there are legitimate reasons to use
/// full images (glibc compatibility, certain system libraries), but the
/// developer should be aware of the tradeoff.
/// </summary>
public class UseAlpineBaseRule : IRuleCheck
{
    public string RuleId         => "SIZE001";
    public string Title          => "Full OS base image — consider Alpine or slim variant";
    public RuleCategory Category => RuleCategory.Size;
    public Severity Severity     => Severity.Info;

    private static readonly Dictionary<string, string> HeavyImageSuggestions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ubuntu"]         = "ubuntu:22.04-minimal or switch to node:20-alpine / python:3.12-alpine",
        ["debian"]         = "debian:bookworm-slim or switch to an alpine-based image",
        ["centos"]         = "alpine:3.19 or a language-specific alpine variant",
        ["fedora"]         = "alpine:3.19",
        ["node"]           = "node:20-alpine (saves ~600MB vs node:20)",
        ["python"]         = "python:3.12-alpine (saves ~800MB vs python:3.12)",
        ["ruby"]           = "ruby:3.3-alpine",
        ["golang"]         = "golang:1.22-alpine (or use FROM scratch for the final stage)",
        ["openjdk"]        = "eclipse-temurin:21-jre-alpine for runtime, or use multi-stage with Alpine build",
        ["maven"]          = "maven:3.9-eclipse-temurin-21-alpine",
        ["gradle"]         = "gradle:8-jdk21-alpine",
        ["php"]            = "php:8.3-fpm-alpine",
        ["nginx"]          = "nginx:1.25-alpine (saves ~100MB vs nginx:1.25)",
        ["httpd"]          = "httpd:2.4-alpine",
        ["postgres"]       = "postgres:16-alpine",
        ["mysql"]          = "mysql:8.0 already fairly lean, or mariadb:11-jammy",
        ["redis"]          = "redis:7-alpine",
    };

    // Tags that already indicate a minimal image — don't flag these
    private static readonly string[] MinimalTagIndicators =
        { "alpine", "slim", "minimal", "scratch", "distroless", "micro", "nano" };

    public IEnumerable<RuleViolation> Evaluate(List<DockerfileInstruction> instructions)
    {
        foreach (var instr in instructions.Where(i => i.IsInstruction("FROM")))
        {
            var image = (instr.BaseImage ?? string.Empty).ToLowerInvariant();

            // Skip scratch — already the leanest possible
            if (image == "scratch") continue;

            // Already using a minimal variant
            if (MinimalTagIndicators.Any(t => image.Contains(t)))
                continue;

            var imageName = image.Split(':')[0].Split('/')[^1]; // strip registry and tag

            if (HeavyImageSuggestions.TryGetValue(imageName, out var suggestion))
            {
                yield return new RuleViolation
                {
                    RuleId        = RuleId,
                    Title         = Title,
                    Category      = Category,
                    Severity      = Severity,
                    LineNumber    = instr.LineNumber,
                    OffendingText = instr.RawText,
                    Message       = $"'{instr.BaseImage}' is a full OS image. It includes many packages your application " +
                                    "doesn't need, increasing image size, pull time, and attack surface.",
                    Suggestion    = $"Consider: {suggestion}",
                };
            }
        }
    }
}