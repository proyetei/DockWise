using System.Text;
using System.Text.RegularExpressions;
using Dockwise.API.Models;

namespace Dockwise.API.Services;

public interface IDockerfileParserService
{
    /// <summary>
    /// Parses a raw Dockerfile string into a list of instructions.
    /// Handles continuation lines, comments, blank lines, and multi-stage builds.
    /// </summary>
    List<DockerfileInstruction> Parse(string rawDockerfile);
}

public class DockerfileParserService : IDockerfileParserService
{
    // Matches the escape directive at the top of a Dockerfile:
    // # escape=` or # escape=\
    private static readonly Regex EscapeDirectiveRegex =
        new(@"^#\s*escape\s*=\s*(?<char>[\\`])", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Matches a FROM instruction and captures the image and optional alias:
    // FROM node:18-alpine AS builder  →  image="node:18-alpine", alias="builder"
    // FROM node:18                    →  image="node:18",         alias=null
    private static readonly Regex FromRegex =
        new(@"^(?<image>\S+)(?:\s+AS\s+(?<alias>\S+))?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public List<DockerfileInstruction> Parse(string rawDockerfile)
    {
        if (string.IsNullOrWhiteSpace(rawDockerfile))
            return new List<DockerfileInstruction>();

        var lines        = SplitIntoLines(rawDockerfile);
        var escapeChar   = DetectEscapeChar(lines);
        var instructions = new List<DockerfileInstruction>();
        var stageIndex   = -1;

        var i = 0;
        while (i < lines.Count)
        {
            var (lineNumber, raw) = lines[i];
            var trimmed = raw.Trim();

            // ----------------------------------------------------------------
            // Blank line
            // ----------------------------------------------------------------
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                instructions.Add(new DockerfileInstruction
                {
                    LineNumber = lineNumber,
                    IsBlank    = true,
                    RawText    = raw,
                });
                i++;
                continue;
            }

            // ----------------------------------------------------------------
            // Comment line
            // ----------------------------------------------------------------
            if (trimmed.StartsWith('#'))
            {
                instructions.Add(new DockerfileInstruction
                {
                    LineNumber  = lineNumber,
                    Instruction = "#",
                    Arguments   = trimmed[1..].Trim(),
                    IsComment   = true,
                    RawText     = raw,
                });
                i++;
                continue;
            }

            // ----------------------------------------------------------------
            // Real instruction, may span multiple lines via escape char
            // ----------------------------------------------------------------
            var (fullText, linesConsumed) = JoinContinuationLines(lines, i, escapeChar);
            var firstLineNumber = lineNumber;
            i += linesConsumed;

            var (keyword, arguments) = SplitKeywordAndArguments(fullText);

            if (string.IsNullOrEmpty(keyword))
                continue;

            // ----------------------------------------------------------------
            // Handle FROM specially to track stage index and alias
            // ----------------------------------------------------------------
            if (keyword.Equals("FROM", StringComparison.OrdinalIgnoreCase))
            {
                stageIndex++;
                var fromMatch  = FromRegex.Match(arguments);
                var baseImage  = fromMatch.Success ? fromMatch.Groups["image"].Value : arguments;
                var stageAlias = fromMatch.Success && fromMatch.Groups["alias"].Success
                    ? fromMatch.Groups["alias"].Value
                    : null;

                instructions.Add(new DockerfileInstruction
                {
                    LineNumber  = firstLineNumber,
                    Instruction = keyword.ToUpperInvariant(),
                    Arguments   = arguments,
                    RawText     = fullText,
                    StageIndex  = stageIndex,
                    StageAlias  = stageAlias,
                    BaseImage   = baseImage,
                });
            }
            else
            {
                instructions.Add(new DockerfileInstruction
                {
                    LineNumber  = firstLineNumber,
                    Instruction = keyword.ToUpperInvariant(),
                    Arguments   = arguments,
                    RawText     = fullText,
                    StageIndex  = stageIndex,  // inherits current stage
                });
            }
        }

        return instructions;
    }

    // -----------------------------------------------------------------------
    // Splits the raw Dockerfile into (1-based lineNumber, lineText) pairs.
    // Normalises \r\n and \r to \n.
    // -----------------------------------------------------------------------
    private static List<(int LineNumber, string Text)> SplitIntoLines(string raw)
    {
        var normalised = raw.Replace("\r\n", "\n").Replace('\r', '\n');
        var split      = normalised.Split('\n');
        var result     = new List<(int, string)>(split.Length);
        for (var i = 0; i < split.Length; i++)
            result.Add((i + 1, split[i]));
        return result;
    }

    // -----------------------------------------------------------------------
    // Reads the escape parser directive from the first non-blank line.
    // Defaults to backslash if not present.
    // -----------------------------------------------------------------------
    private static char DetectEscapeChar(List<(int, string Text)> lines)
    {
        foreach (var (_, text) in lines)
        {
            var trimmed = text.Trim();
            if (string.IsNullOrWhiteSpace(trimmed)) continue;

            var match = EscapeDirectiveRegex.Match(trimmed);
            if (match.Success)
                return match.Groups["char"].Value[0];

            // First non-blank non-directive line — stop looking
            break;
        }
        return '\\';
    }

    // -----------------------------------------------------------------------
    // Starting at index `start`, joins all continuation lines (those ending
    // with the escape character) into a single logical instruction string.
    // Returns the joined text and how many raw lines were consumed.
    // -----------------------------------------------------------------------
    private static (string JoinedText, int LinesConsumed) JoinContinuationLines(
        List<(int LineNumber, string Text)> lines,
        int start,
        char escapeChar)
    {
        var sb       = new StringBuilder();
        var consumed = 0;

        for (var i = start; i < lines.Count; i++)
        {
            consumed++;
            var text    = lines[i].Text;
            var trimmed = text.TrimEnd();

            if (trimmed.EndsWith(escapeChar))
            {
                // Strip the escape character and join with the next line
                sb.Append(trimmed[..^1].TrimEnd());
                sb.Append(' ');
            }
            else
            {
                sb.Append(trimmed);
                break;
            }
        }

        return (sb.ToString().Trim(), consumed);
    }

    // -----------------------------------------------------------------------
    // Splits "RUN apt-get update && apt-get install -y curl"
    // into keyword="RUN", arguments="apt-get update && apt-get install -y curl"
    // -----------------------------------------------------------------------
    private static (string Keyword, string Arguments) SplitKeywordAndArguments(string line)
    {
        var trimmed = line.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return (string.Empty, string.Empty);

        var spaceIndex = trimmed.IndexOf(' ');
        if (spaceIndex == -1)
            return (trimmed, string.Empty);

        var keyword   = trimmed[..spaceIndex].Trim();
        var arguments = trimmed[(spaceIndex + 1)..].Trim();
        return (keyword, arguments);
    }
}