using Dockwise.API.Models;

namespace Dockwise.API.Rules.Performance;

/// <summary>
/// PERF001 — Dependency installation must come before copying application source.
///
/// The most common cache-busting mistake in Dockerfiles:
///
///   WRONG (cache broken on every source change):
///     COPY . .
///     RUN npm install
///
///   CORRECT (install layer only rebuilds when package.json changes):
///     COPY package.json package-lock.json ./
///     RUN npm install
///     COPY . .
///
/// This rule detects when a broad COPY (. or src/) appears before a
/// package installation RUN command within the same build stage.
/// </summary>
public class LayerOrderingRule : IRuleCheck
{
    public string RuleId         => "PERF001";
    public string Title          => "COPY before dependency install breaks layer cache";
    public RuleCategory Category => RuleCategory.Performance;
    public Severity Severity     => Severity.Critical;

    // RUN commands that install dependencies — any of these after a broad COPY is a problem
    private static readonly string[] InstallPatterns =
    {
        "npm install", "npm ci",
        "yarn install", "yarn",
        "pnpm install",
        "pip install", "pip3 install",
        "pip install -r",
        "dotnet restore",
        "mvn install", "mvn package", "mvn dependency:resolve",
        "gradle build", "gradle dependencies",
        "composer install",
        "bundle install",
        "go mod download", "go get",
        "cargo build", "cargo fetch",
        "apk add", "apt-get install", "apt install",
        "yum install", "dnf install",
    };

    // These COPY sources are "broad" — they copy the whole project
    private static readonly string[] BroadCopySources = { ". .", "./ .", ". ./", "./ ./" };

    public IEnumerable<RuleViolation> Evaluate(List<DockerfileInstruction> instructions)
    {
        // Evaluate per-stage independently — a broad COPY in stage 0 doesn't
        // affect the layer cache of stage 1
        var stages = instructions
            .Where(i => !i.IsComment && !i.IsBlank)
            .GroupBy(i => i.StageIndex)
            .Where(g => g.Key >= 0);

        foreach (var stage in stages)
        {
            var stageInstructions = stage.OrderBy(i => i.LineNumber).ToList();
            DockerfileInstruction? broadCopy = null;

            foreach (var instr in stageInstructions)
            {
                // Track the first broad COPY we encounter
                if (instr.IsInstruction("COPY") && IsBroadCopy(instr.Arguments))
                {
                    broadCopy ??= instr;
                    continue;
                }

                // If we've seen a broad COPY and now see a dependency install — flag it
                if (broadCopy != null && instr.IsInstruction("RUN") && IsInstallCommand(instr.Arguments))
                {
                    yield return new RuleViolation
                    {
                        RuleId        = RuleId,
                        Title         = Title,
                        Category      = Category,
                        Severity      = Severity,
                        LineNumber    = broadCopy.LineNumber,
                        OffendingText = broadCopy.RawText,
                        Message       = $"'{broadCopy.RawText.Trim()}' on line {broadCopy.LineNumber} copies all source files " +
                                        $"before the dependency install on line {instr.LineNumber}. " +
                                        "Any source file change will invalidate the install layer and force a full reinstall.",
                        Suggestion    = "Copy only the dependency manifest files first, run the install, then copy the rest:\n" +
                                        "  COPY package.json package-lock.json ./\n" +
                                        "  RUN npm ci\n" +
                                        "  COPY . .",
                    };

                    // One violation per stage is enough — don't spam
                    break;
                }
            }
        }
    }

    private static bool IsBroadCopy(string arguments)
    {
        var trimmed = arguments.Trim();
        return BroadCopySources.Any(s =>
            trimmed.Equals(s, StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith(". ", StringComparison.Ordinal) ||
            trimmed.StartsWith("./ ", StringComparison.Ordinal));
    }

    private static bool IsInstallCommand(string arguments) =>
        InstallPatterns.Any(p => arguments.Contains(p, StringComparison.OrdinalIgnoreCase));
}