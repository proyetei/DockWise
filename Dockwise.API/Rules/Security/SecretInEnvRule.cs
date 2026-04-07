using System.Text.RegularExpressions;
using Dockwise.API.Models;

namespace Dockwise.API.Rules.Security;

/// <summary>
/// SEC003 — Secrets must not be hardcoded in ENV or ARG instructions.
/// ENV values are baked into every image layer and visible via
/// "docker inspect". ARG values appear in the build history.
/// Both are unsafe for credentials.
/// </summary>
public class SecretInEnvRule : IRuleCheck
{
    public string RuleId         => "SEC003";
    public string Title          => "Potential secret in ENV or ARG";
    public RuleCategory Category => RuleCategory.Security;
    public Severity Severity     => Severity.Critical;

    // Key names that strongly suggest a secret value
    private static readonly Regex SecretKeyPattern = new(
        @"(?:^|_)(?:PASSWORD|PASSWD|SECRET|TOKEN|API[_-]?KEY|APIKEY|PRIVATE[_-]?KEY|ACCESS[_-]?KEY|" +
        @"AUTH[_-]?KEY|CREDENTIALS|CERT|SIGNING[_-]?KEY|ENCRYPTION[_-]?KEY|DATABASE[_-]?URL|DB[_-]?PASS)(?:$|_)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Looks like it has a real value (not empty, not a variable reference)
    private static readonly Regex HasNonEmptyValue = new(
        @"=\s*(?!\$\{)[^\s""']+|=\s*""[^""]{3,}""|=\s*'[^']{3,}'",
        RegexOptions.Compiled);

    public IEnumerable<RuleViolation> Evaluate(List<DockerfileInstruction> instructions)
    {
        var targets = instructions.Where(i =>
            i.IsInstruction("ENV") || i.IsInstruction("ARG"));

        foreach (var instr in targets)
        {
            var pairs = ExtractKeyValuePairs(instr);

            foreach (var (key, hasValue) in pairs)
            {
                if (!SecretKeyPattern.IsMatch(key))
                    continue;

                // ARG with no default value is fine — the secret is passed at build time
                if (instr.IsInstruction("ARG") && !hasValue)
                    continue;

                var instrType = instr.Instruction;
                yield return new RuleViolation
                {
                    RuleId        = RuleId,
                    Title         = Title,
                    Category      = Category,
                    Severity      = Severity,
                    LineNumber    = instr.LineNumber,
                    OffendingText = instr.RawText,
                    Message       = $"'{key}' in {instrType} looks like a secret and may contain a hardcoded credential. " +
                                    $"{instrType} values are visible in 'docker inspect' and image history.",
                    Suggestion    = "Use Docker build secrets (--secret flag) or pass the value at runtime via " +
                                    "environment variables instead of baking it into the image:\n" +
                                    "  docker run -e MY_SECRET=value myimage\n" +
                                    "Or for build-time secrets: RUN --mount=type=secret,id=mysecret ...",
                };
            }
        }
    }

    /// <summary>
    /// Extracts (key, hasNonEmptyValue) pairs from ENV or ARG arguments.
    /// Handles both formats:
    ///   ENV KEY=value KEY2=value2   (preferred multi-value format)
    ///   ENV KEY value               (legacy single-value format)
    ///   ARG KEY                     (no default — safe)
    ///   ARG KEY=default             (has default — check it)
    /// </summary>
    private static IEnumerable<(string Key, bool HasValue)> ExtractKeyValuePairs(DockerfileInstruction instr)
    {
        var args = instr.Arguments.Trim();
        if (string.IsNullOrEmpty(args))
            yield break;

        if (args.Contains('='))
        {
            // KEY=value format — may have multiple pairs
            // Naive split on spaces, then re-join quoted sections
            foreach (var token in TokenizeEnvLine(args))
            {
                var eqIdx = token.IndexOf('=');
                if (eqIdx == -1)
                {
                    yield return (token, false);
                    continue;
                }
                var key   = token[..eqIdx].Trim();
                var value = token[(eqIdx + 1)..].Trim(' ', '"', '\'');
                yield return (key, !string.IsNullOrEmpty(value));
            }
        }
        else
        {
            // Legacy "ENV KEY value" format — single key, rest is value
            var spaceIdx = args.IndexOf(' ');
            if (spaceIdx == -1)
            {
                // ARG KEY with no default
                yield return (args, false);
            }
            else
            {
                var key   = args[..spaceIdx].Trim();
                var value = args[(spaceIdx + 1)..].Trim();
                yield return (key, !string.IsNullOrEmpty(value));
            }
        }
    }

    private static IEnumerable<string> TokenizeEnvLine(string line)
    {
        // Simple tokenizer: split on spaces not inside quotes
        var tokens  = new List<string>();
        var current = new System.Text.StringBuilder();
        var inQuote = false;
        var quoteChar = ' ';

        foreach (var ch in line)
        {
            if (inQuote)
            {
                current.Append(ch);
                if (ch == quoteChar) inQuote = false;
            }
            else if (ch == '"' || ch == '\'')
            {
                inQuote   = true;
                quoteChar = ch;
                current.Append(ch);
            }
            else if (ch == ' ')
            {
                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }
            }
            else
            {
                current.Append(ch);
            }
        }

        if (current.Length > 0)
            tokens.Add(current.ToString());

        return tokens;
    }
}