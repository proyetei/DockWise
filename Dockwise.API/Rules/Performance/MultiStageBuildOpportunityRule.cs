using Dockwise.API.Models;

namespace Dockwise.API.Rules.Performance;

/// <summary>
/// PERF003 — Build tools detected without a multi-stage build.
///
/// If this Dockerfile installs a compiler, build system, or SDK but does NOT use multi-stage builds, those tools end up in the
/// final image thus inflating its size significantly (often by hundreds of MB).
///
/// Examples:
///   - node + npm build → final image only needs the compiled dist, not node_modules/devDeps
///   - dotnet SDK → final image only needs the ASP.NET runtime
///   - gcc/make → final image only needs the compiled binary
/// </summary>
public class MultiStageBuildOpportunityRule : IRuleCheck
{
    public string RuleId         => "PERF003";
    public string Title          => "Multi-stage build opportunity detected";
    public RuleCategory Category => RuleCategory.Performance;
    public Severity Severity     => Severity.Warning;

    // Build tool signatures — if any of these appear in RUN commands
    // and there's only one FROM, we suggest a multi-stage build
    private static readonly (string Pattern, string Ecosystem)[] BuildToolSignatures =
    {
        ("npm run build",          "Node.js"),
        ("npm run compile",        "Node.js"),
        ("yarn build",             "Node.js"),
        ("tsc ",                   "TypeScript"),
        ("dotnet build",           ".NET"),
        ("dotnet publish",         ".NET"),
        ("mvn package",            "Java/Maven"),
        ("mvn install",            "Java/Maven"),
        ("gradle build",           "Java/Gradle"),
        ("gradle assemble",        "Java/Gradle"),
        ("go build",               "Go"),
        ("cargo build --release",  "Rust"),
        ("gcc ",                   "C/C++"),
        ("g++ ",                   "C/C++"),
        ("make ",                  "C/C++/Make"),
        ("cmake ",                 "CMake"),
        ("pip install",            "Python"),
        ("pip3 install",           "Python"),
    };

    public IEnumerable<RuleViolation> Evaluate(List<DockerfileInstruction> instructions)
    {
        var realInstructions = instructions
            .Where(i => !i.IsComment && !i.IsBlank)
            .ToList();

        var fromInstructions = realInstructions.Where(i => i.IsInstruction("FROM")).ToList();

        // Already uses multi-stage — no suggestion needed
        if (fromInstructions.Count > 1)
            yield break;

        var runInstructions = realInstructions.Where(i => i.IsInstruction("RUN")).ToList();

        foreach (var run in runInstructions)
        {
            foreach (var (pattern, ecosystem) in BuildToolSignatures)
            {
                if (!run.Arguments.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                    continue;

                yield return new RuleViolation
                {
                    RuleId        = RuleId,
                    Title         = Title,
                    Category      = Category,
                    Severity      = Severity,
                    LineNumber    = run.LineNumber,
                    OffendingText = run.RawText,
                    Message       = $"{ecosystem} build tools are installed and used but there is only one build stage. " +
                                    "The build toolchain and intermediate artifacts will be included in the final image, " +
                                    "significantly increasing its size.",
                    Suggestion    = $"Use a multi-stage build to separate the build environment from the runtime image:\n" +
                                    $"  # Stage 1: build\n" +
                                    $"  FROM <build-image> AS builder\n" +
                                    $"  ... build steps ...\n\n" +
                                    $"  # Stage 2: runtime (only copies compiled output)\n" +
                                    $"  FROM <runtime-image>\n" +
                                    $"  COPY --from=builder /app/dist ./dist",
                };

                // One violation per RUN is enough
                break;
            }
        }
    }
}