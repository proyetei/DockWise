using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Dockwise.API.Data;
using Dockwise.API.Data.Entities;
using Dockwise.API.Models;
using Google.Apis.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace Dockwise.API.Services;

public interface IAuthService
{
    Task<AuthResponse?> RegisterAsync(RegisterRequest request);
    Task<AuthResponse?> LoginAsync(LoginRequest request);
    Task<AuthResponse?> GoogleLoginAsync(string idToken);
}

public class AuthService : IAuthService
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;
    private readonly ILogger<AuthService> _logger;

    public AuthService(AppDbContext db, IConfiguration config, ILogger<AuthService> logger)
    {
        _db     = db;
        _config = config;
        _logger = logger;
    }

    public async Task<AuthResponse?> RegisterAsync(RegisterRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        if (await _db.Users.AnyAsync(u => u.Email == email))
            return null; // email already taken

        var user = new User
        {
            Id           = Guid.NewGuid(),
            Email        = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            CreatedAt    = DateTime.UtcNow,
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        return BuildToken(user);
    }

    public async Task<AuthResponse?> LoginAsync(LoginRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user  = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);

        if (user is null || user.PasswordHash is null)
            return null;

        if (!BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            return null;

        return BuildToken(user);
    }

    public async Task<AuthResponse?> GoogleLoginAsync(string idToken)
    {
        try
        {
            var clientId = _config["Google:ClientId"];
            if (string.IsNullOrWhiteSpace(clientId))
            {
                _logger.LogError("Google:ClientId is not configured");
                return null;
            }

            // Verify the token with Google — checks signature, expiry, and audience
            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken, new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = [clientId],
            });

            var email     = payload.Email.Trim().ToLowerInvariant();
            var googleSub = payload.Subject;

            // Find by Google sub first (most reliable), then fall back to email
            var user = await _db.Users.FirstOrDefaultAsync(u => u.GoogleSub == googleSub)
                    ?? await _db.Users.FirstOrDefaultAsync(u => u.Email == email);

            if (user is null)
            {
                // First-time Google login — create the account
                user = new User
                {
                    Id        = Guid.NewGuid(),
                    Email     = email,
                    GoogleSub = googleSub,
                    CreatedAt = DateTime.UtcNow,
                };
                _db.Users.Add(user);
            }
            else if (user.GoogleSub is null)
            {
                // Existing email/password account — link Google to it
                user.GoogleSub = googleSub;
            }

            await _db.SaveChangesAsync();

            return BuildToken(user);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Google token validation failed: {Message}", ex.Message);
            return null;
        }
    }

    private AuthResponse BuildToken(User user)
    {
        var jwtSection = _config.GetSection("Jwt");
        var secret     = jwtSection["Secret"]
            ?? throw new InvalidOperationException("Jwt:Secret is not configured.");

        var key    = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var creds  = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expiry = DateTime.UtcNow.AddDays(double.Parse(jwtSection["ExpiryDays"] ?? "7"));

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub,   user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(JwtRegisteredClaimNames.Jti,   Guid.NewGuid().ToString()),
        };

        var token = new JwtSecurityToken(
            issuer:             jwtSection["Issuer"],
            audience:           jwtSection["Audience"],
            claims:             claims,
            expires:            expiry,
            signingCredentials: creds);

        return new AuthResponse
        {
            Token     = new JwtSecurityTokenHandler().WriteToken(token),
            Email     = user.Email,
            UserId    = user.Id,
            ExpiresAt = expiry,
        };
    }
}
