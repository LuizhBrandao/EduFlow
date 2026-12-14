using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using EduFlow.Application.Interfaces;
using EduFlow.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace EduFlow.Infrastructure.Security;

public static class JwtOptionsResolver
{
    public const string SecurityStampClaimType = "security_stamp";

    public static string ResolveSecretKey(IConfiguration configuration, bool isProduction)
    {
        var configured = configuration["Jwt:SecretKey"];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            if (Encoding.UTF8.GetByteCount(configured) < 32)
                throw new InvalidOperationException("A chave Jwt:SecretKey deve possuir no mínimo 32 bytes (256 bits) para assinatura HMAC-SHA256.");

            return configured;
        }

        if (isProduction)
            throw new InvalidOperationException("Jwt:SecretKey não foi configurada para o ambiente de Produção. Defina a variável de ambiente Jwt__SecretKey.");

        // Chave efêmera determinística por processo apenas para cenários locais/testes sem configuração explícita
        return EphemeralDevSecret;
    }

    private static readonly string EphemeralDevSecret =
        $"EduFlow-DevOnly-{Convert.ToHexString(RandomNumberGenerator.GetBytes(24))}";
}

public sealed class JwtTokenService(IConfiguration configuration) : IJwtTokenService
{
    public string GenerateToken(User user)
    {
        var env = configuration["ASPNETCORE_ENVIRONMENT"] ?? "Development";
        var isProd = string.Equals(env, "Production", StringComparison.OrdinalIgnoreCase);

        var secret = JwtOptionsResolver.ResolveSecretKey(configuration, isProd);
        var issuer = string.IsNullOrWhiteSpace(configuration["Jwt:Issuer"]) ? "EduFlow.Api" : configuration["Jwt:Issuer"]!;
        var audience = string.IsNullOrWhiteSpace(configuration["Jwt:Audience"]) ? "EduFlow.Client" : configuration["Jwt:Audience"]!;

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim(JwtOptionsResolver.SecurityStampClaimType, user.SecurityStamp)
        };

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddHours(2),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const int DefaultIterations = 210_000;
    private const int LegacyIterations = 100_000;
    private const int SaltSize = 16;
    private const int KeySize = 32;

    public string Hash(string password)
    {
        if (string.IsNullOrEmpty(password))
            throw new ArgumentException("A senha não pode ser vazia.", nameof(password));

        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, DefaultIterations, HashAlgorithmName.SHA256, KeySize);
        return $"v2.{DefaultIterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string hash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(hash))
            return false;

        try
        {
            var parts = hash.Split('.');
            int iterations;
            byte[] salt;
            byte[] expected;

            if (parts.Length == 4 && parts[0] == "v2" && int.TryParse(parts[1], out iterations) && iterations >= 10_000)
            {
                salt = Convert.FromBase64String(parts[2]);
                expected = Convert.FromBase64String(parts[3]);
            }
            else if (parts.Length == 2)
            {
                iterations = LegacyIterations;
                salt = Convert.FromBase64String(parts[0]);
                expected = Convert.FromBase64String(parts[1]);
            }
            else
            {
                return false;
            }

            if (salt.Length == 0 || expected.Length == 0)
                return false;

            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

public sealed class SensitiveDataMasker : IDataMasker
{
    private static readonly Regex SensitiveFieldRegex = new(
        "\"(password|passwordHash|currentPassword|newPassword|token|accessToken|refreshToken|apiKey|authorization|cpf|rg|secret)\"\\s*:\\s*\"(?:\\\\.|[^\"\\\\])*\"",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex InlineCpfRegex = new(
        @"\b\d{3}\.?\d{3}\.?\d{3}-?\d{2}\b",
        RegexOptions.Compiled);

    public string MaskEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return "***";

        var trimmed = email.Trim();
        var atIndex = trimmed.IndexOf('@');
        if (atIndex <= 0 || atIndex >= trimmed.Length - 1)
            return "***";

        var local = trimmed[..atIndex];
        var domain = trimmed[(atIndex + 1)..];
        if (!domain.Contains('.'))
            return "***";

        var visible = local.Length > 2 ? local[..2] : local[..1];
        return $"{visible}***@{domain}";
    }

    public string MaskPayload(string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
            return "{}";

        var maskedFields = SensitiveFieldRegex.Replace(rawJson, "\"$1\":\"***MASKED***\"");
        return InlineCpfRegex.Replace(maskedFields, "***.***.***-**");
    }
}
