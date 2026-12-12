using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using EduFlow.Application.Interfaces;
using EduFlow.Domain.Entities;
using EduFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace EduFlow.Infrastructure.Security;

public sealed class JwtTokenService(IConfiguration configuration) : IJwtTokenService
{
    public string GenerateToken(User user)
    {
        var secret = configuration["Jwt:SecretKey"] ?? "EduFlow-Super-Secret-Key-SESI-SP-2026-Min32Chars!";
        var issuer = configuration["Jwt:Issuer"] ?? "EduFlow.Api";
        var audience = configuration["Jwt:Audience"] ?? "EduFlow.Client";

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Role, user.Role.ToString())
        };

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    public string Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
        return $"{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string hash)
    {
        var parts = hash.Split('.');
        if (parts.Length != 2) return false;
        byte[] salt = Convert.FromBase64String(parts[0]);
        byte[] expected = Convert.FromBase64String(parts[1]);
        byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}

public sealed class SensitiveDataMasker : IDataMasker
{
    private static readonly Regex SensitiveFieldRegex = new(
        "\"(password|passwordHash|token|cpf|secret)\"\\s*:\\s*\"[^\"]*\"",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public string MaskEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@')) return "***";
        var parts = email.Split('@');
        var local = parts[0];
        var visible = local.Length > 2 ? local[..2] : local[..1];
        return $"{visible}***@{parts[1]}";
    }

    public string MaskPayload(string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson)) return "{}";
        return SensitiveFieldRegex.Replace(rawJson, "\"$1\":\"***MASKED***\"");
    }
}

public sealed class CsvReportExporter : ICsvExporter
{
    public byte[] ExportCourseReportCsv(IEnumerable<(string StudentName, string EmailMasked, string Status, decimal ProgressPercent, string? CertificateCode)> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Aluno;Email (LGPD);Status;Progresso (%);Certificado");
        foreach (var r in rows)
        {
            sb.AppendLine($"{r.StudentName};{r.EmailMasked};{r.Status};{r.ProgressPercent:F2};{r.CertificateCode ?? "Pendente"}");
        }
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }
}

public sealed class JsonLogicalBackupService(EduFlowDbContext db) : ILogicalBackupService
{
    public async Task<string> ExportDatabaseAsJsonAsync(CancellationToken ct = default)
    {
        var snapshot = new
        {
            ExportedAtUtc = DateTime.UtcNow,
            Version = "1.0",
            Users = await db.Users.AsNoTracking().Select(u => new
            {
                u.Id, u.FullName, u.Email, u.Role, u.Points, u.Badges, u.IsActive, u.CreatedAt
            }).ToListAsync(ct),
            Courses = await db.Courses.AsNoTracking()
                .Include(c => c.Modules).ThenInclude(m => m.Lessons)
                .Include(c => c.Quizzes).ThenInclude(q => q.Questions)
                .ToListAsync(ct),
            Enrollments = await db.Enrollments.AsNoTracking().ToListAsync(ct),
            QuizAttempts = await db.QuizAttempts.AsNoTracking().ToListAsync(ct)
        };

        return JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true });
    }
}
