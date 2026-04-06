using System.ComponentModel.DataAnnotations;

namespace Dockwise.API.Models;

/// <summary>
/// Request body for POST /api/analysis
/// </summary>
public class AnalysisRequest
{
    /// <summary>
    /// Raw Dockerfile content pasted by the user.
    /// </summary>
    [Required]
    [MinLength(10, ErrorMessage = "Dockerfile content is too short.")]
    [MaxLength(100_000, ErrorMessage = "Dockerfile content exceeds the 100KB limit.")]
    public string DockerfileContent { get; init; } = string.Empty;

    /// <summary>
    /// Browser-generated session ID stored in localStorage.
    /// Used to associate analyses with a browser session without requiring auth.
    /// Frontend generates this as a UUID on first visit and persists it.
    /// </summary>
    [MaxLength(64)]
    public string? SessionId { get; init; }
}