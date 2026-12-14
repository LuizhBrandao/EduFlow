using EduFlow.Domain.Enums;
using EduFlow.Domain.Exceptions;
using EduFlow.Domain.ValueObjects;

namespace EduFlow.Domain.Entities;

public class User
{
    private List<string> _badges = new();

    public Guid Id { get; private set; } = Guid.NewGuid();
    public string FullName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public UserRole Role { get; private set; } = UserRole.Student;
    public int Points { get; private set; }
    public IReadOnlyList<string> Badges => _badges.AsReadOnly();
    public bool IsActive { get; private set; } = true;
    public string SecurityStamp { get; private set; } = Guid.NewGuid().ToString("N");
    public DateTime PrivacyPolicyAcceptedAt { get; private set; } = DateTime.UtcNow;
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public DateTime? AnonymizedAt { get; private set; }

    private User() { }

    public User(string fullName, string email, string passwordHash, UserRole role)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainException("Nome completo é obrigatório.");
        if (fullName.Trim().Length > 160)
            throw new DomainException("Nome completo deve ter no máximo 160 caracteres.");
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainException("Hash de senha é obrigatório.");

        var validatedEmail = new EmailAddress(email);

        FullName = fullName.Trim();
        Email = validatedEmail.Value;
        PasswordHash = passwordHash;
        Role = role;
        SecurityStamp = Guid.NewGuid().ToString("N");
        PrivacyPolicyAcceptedAt = DateTime.UtcNow;
    }

    public void AddPoints(int points)
    {
        if (!IsActive || AnonymizedAt is not null)
            throw new DomainException("Não é permitido atribuir pontos a uma conta inativa ou anonimizada.");
        if (points > 0)
        {
            Points += points;
        }
    }

    public void AwardBadge(string badge)
    {
        if (!IsActive || AnonymizedAt is not null)
            throw new DomainException("Não é permitido atribuir medalhas a uma conta inativa ou anonimizada.");

        if (!string.IsNullOrWhiteSpace(badge))
        {
            var trimmed = badge.Trim();
            if (!_badges.Contains(trimmed))
            {
                _badges.Add(trimmed);
            }
        }
    }

    /// <summary>
    /// LGPD Art. 18, III - Direito de correção de dados incompletos, inexatos ou desatualizados.
    /// </summary>
    public void UpdatePersonalData(string fullName, string email, string? newPasswordHash = null)
    {
        if (!IsActive || AnonymizedAt is not null)
            throw new DomainException("Não é possível alterar dados de uma conta inativa ou anonimizada.");
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainException("Nome completo é obrigatório.");
        if (fullName.Trim().Length > 160)
            throw new DomainException("Nome completo deve ter no máximo 160 caracteres.");

        var validatedEmail = new EmailAddress(email);
        FullName = fullName.Trim();
        Email = validatedEmail.Value;

        if (!string.IsNullOrWhiteSpace(newPasswordHash))
        {
            PasswordHash = newPasswordHash;
            SecurityStamp = Guid.NewGuid().ToString("N");
        }
    }

    /// <summary>
    /// LGPD Art. 18, VI - Direito ao esquecimento / anonimização irreversível preservando integridade estatística.
    /// </summary>
    public void Anonymize()
    {
        if (AnonymizedAt is not null)
            return;

        var shortId = Id.ToString("N")[..8];
        FullName = $"Usuário Anonimizado {shortId}";
        Email = $"anon-{shortId}@anonymized.eduflow.local";
        PasswordHash = "ANONYMIZED";
        IsActive = false;
        SecurityStamp = Guid.NewGuid().ToString("N");
        AnonymizedAt = DateTime.UtcNow;
    }
}
