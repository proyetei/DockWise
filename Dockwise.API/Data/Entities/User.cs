using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Dockwise.API.Data.Entities;

[Table("users")]
public class User
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("email")]
    [MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Null for Google OAuth users — they authenticate via Google, not a password.
    /// </summary>
    [Column("password_hash")]
    public string? PasswordHash { get; set; }

    /// <summary>
    /// Google's stable unique user identifier (the "sub" claim in their ID token).
    /// Null for email/password users.
    /// </summary>
    [Column("google_sub")]
    [MaxLength(128)]
    public string? GoogleSub { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<AnalysisRecord> AnalysisRecords { get; set; } = [];
}
