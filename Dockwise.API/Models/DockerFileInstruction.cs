namespace Dockwise.API.Models;

/// <summary>
/// Represents a single parsed instruction from a Dockerfile.
/// Comments and blank lines are captured but marked accordingly
/// so rules can skip them cleanly.
/// </summary>
public class DockerfileInstruction
{
    /// <summary>
    /// 1-based line number of the instruction in the original Dockerfile.
    /// For continuation lines (ending with \), this is the FIRST line of the block.
    /// </summary>
    public int LineNumber { get; init; }

    /// <summary>
    /// The instruction keyword in uppercase: FROM, RUN, COPY, etc.
    /// Empty string for blank lines. "#" for comments.
    /// </summary>
    public string Instruction { get; init; } = string.Empty;

    /// <summary>
    /// Everything after the instruction keyword, trimmed.
    /// For a multi-stage FROM like "FROM node:18 AS builder", this is "node:18 AS builder".
    /// </summary>
    public string Arguments { get; init; } = string.Empty;

    /// <summary>
    /// The raw text of the full instruction as it appeared in the Dockerfile,
    /// with continuation lines joined. Useful for displaying in the UI.
    /// </summary>
    public string RawText { get; init; } = string.Empty;

    /// <summary>
    /// True if this line is a comment (starts with #).
    /// </summary>
    public bool IsComment { get; init; }

    /// <summary>
    /// True if this line is blank or whitespace only.
    /// </summary>
    public bool IsBlank { get; init; }

    /// <summary>
    /// For FROM instructions only the stage index (0-based).
    /// A single-stage Dockerfile has one FROM at stage 0.
    /// Multi-stage Dockerfiles increment this with each FROM.
    /// -1 for all non-FROM instructions.
    /// </summary>
    public int StageIndex { get; init; } = -1;

    /// <summary>
    /// For FROM instructions with AS alias e.g. "FROM node:18 AS builder" → "builder".
    /// Null if no alias.
    /// </summary>
    public string? StageAlias { get; init; }

    /// <summary>
    /// The base image string for FROM instructions e.g. "node:18-alpine".
    /// Null for all other instructions.
    /// </summary>
    public string? BaseImage { get; init; }

    // -----------------------------------------------------------------------
    // Convenience helpers used frequently in rules
    // -----------------------------------------------------------------------

    public bool IsInstruction(string keyword) =>
        !IsComment && !IsBlank &&
        Instruction.Equals(keyword, StringComparison.OrdinalIgnoreCase);

    public bool ArgumentsContain(string value, StringComparison comparison = StringComparison.OrdinalIgnoreCase) =>
        Arguments.Contains(value, comparison);
}