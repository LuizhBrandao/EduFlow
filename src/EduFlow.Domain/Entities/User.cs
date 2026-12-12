using EduFlow.Domain.Enums;

namespace EduFlow.Domain.Entities;

public class User
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string FullName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public UserRole Role { get; private set; } = UserRole.Student;
    public int Points { get; private set; }
    public List<string> Badges { get; private set; } = new();
    public bool IsActive { get; private set; } = true;
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public DateTime? AnonymizedAt { get; private set; }

    private User() { }

    public User(string fullName, string email, string passwordHash, UserRole role)
    {
        if (string.IsNullOrWhiteSpace(fullName)) throw new ArgumentException("Nome completo é obrigatório.");
        if (string.IsNullOrWhiteSpace(email)) throw new ArgumentException("E-mail é obrigatório.");
        if (string.IsNullOrWhiteSpace(passwordHash)) throw new ArgumentException("Hash de senha é obrigatório.");

        FullName = fullName.Trim();
        Email = email.Trim().ToLowerInvariant();
        PasswordHash = passwordHash;
        Role = role;
    }

    public void AddPoints(int points)
    {
        if (points > 0) Points += points;
    }

    public void AwardBadge(string badge)
    {
        if (!string.IsNullOrWhiteSpace(badge) && !Badges.Contains(badge))
        {
            Badges.Add(badge);
        }
    }

    /// <summary>
    /// LGPD - Direito ao esquecimento: anonimiza dados pessoais preservando integridade referencial e estatística.
    /// </summary>
    public void Anonymize()
    {
        var shortId = Id.ToString("N")[..8];
        FullName = $"Usuário Anonimizado {shortId}";
        Email = $"anon-{shortId}@anonymized.eduflow.local";
        PasswordHash = "ANONYMIZED";
        IsActive = false;
        AnonymizedAt = DateTime.UtcNow;
    }
}
