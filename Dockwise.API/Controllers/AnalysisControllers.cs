using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Dockwise.API.Models;
using Dockwise.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dockwise.API.Controllers;

[ApiController]
[Route("api/analysis")]
[Produces("application/json")]
public class AnalysisController : ControllerBase
{
    private readonly IAnalysisEngineService  _engine;
    private readonly IAnalysisHistoryService _history;
    private readonly ILogger<AnalysisController> _logger;

    public AnalysisController(
        IAnalysisEngineService engine,
        IAnalysisHistoryService history,
        ILogger<AnalysisController> logger)
    {
        _engine  = engine;
        _history = history;
        _logger  = logger;
    }

    /// <summary>
    /// Submit a Dockerfile for analysis.
    /// Returns a full scored report with per-line violations and fix suggestions.
    /// If an authenticated user submits, the analysis is linked to their account.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(AnalysisReport), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Analyze([FromBody] AnalysisRequest request)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        try
        {
            var userId = GetUserIdFromToken();
            var report = _engine.Analyze(request.DockerfileContent);

            await _history.SaveAsync(
                rawDockerfile: request.DockerfileContent,
                sessionId:     request.SessionId,
                report:        report,
                userId:        userId);

            _logger.LogInformation(
                "Analysis {Id} completed — score {Score} ({Grade}), {Violations} violations",
                report.Id, report.OverallScore, report.Grade, report.ViolationSummary.Total);

            return Ok(report);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled error during Dockerfile analysis");
            return StatusCode(500, new { error = "Analysis failed. Please try again." });
        }
    }

    /// <summary>
    /// Retrieve a past analysis by its ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(AnalysisReport), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id)
    {
        var report = await _history.GetByIdAsync(id);
        if (report is null)
            return NotFound(new { error = $"Analysis '{id}' not found." });

        return Ok(report);
    }

    /// <summary>
    /// Get all analyses for a browser session (most recent first).
    /// The frontend passes the session ID it generated on first visit.
    /// </summary>
    [HttpGet("session/{sessionId}")]
    [ProducesResponseType(typeof(List<AnalysisReport>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetBySession(string sessionId, [FromQuery] int limit = 20)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || sessionId.Length > 64)
            return BadRequest(new { error = "Invalid session ID." });

        var reports = await _history.GetBySessionAsync(sessionId, limit);
        return Ok(reports);
    }

    /// <summary>
    /// Get all analyses for the authenticated user (most recent first).
    /// Requires a valid JWT token in the Authorization header.
    /// </summary>
    [HttpGet("user")]
    [Authorize]
    [ProducesResponseType(typeof(List<AnalysisReport>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetByUser([FromQuery] int limit = 20)
    {
        var userId = GetUserIdFromToken();
        if (userId is null)
            return Unauthorized(new { error = "Invalid token." });

        var reports = await _history.GetByUserAsync(userId.Value, limit);
        return Ok(reports);
    }

    // Extracts the user ID from the JWT sub claim if the request is authenticated.
    private Guid? GetUserIdFromToken()
    {
        var sub = User.FindFirstValue(JwtRegisteredClaimNames.Sub)
               ?? User.FindFirstValue(ClaimTypes.NameIdentifier);

        return sub is not null && Guid.TryParse(sub, out var id) ? id : null;
    }
}
