using System.Text.RegularExpressions;
using EduFlow.Domain.Exceptions;

namespace EduFlow.Domain.ValueObjects;

public sealed record EmailAddress
{
    private static readonly Regex EmailRegex = new(
        @"^[a-zA-Z0-9.!#$%&'*+/=?^_`{|}~-]+@[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?(?:\.[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?)+$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public string Value { get; }

    public EmailAddress(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException("E-mail é obrigatório.");

        var normalized = value.Trim().ToLowerInvariant();
        if (normalized.Length > 160 || !EmailRegex.IsMatch(normalized))
            throw new DomainException("Formato de e-mail inválido.");

        Value = normalized;
    }

    public override string ToString() => Value;
    public static implicit operator string(EmailAddress email) => email.Value;
}

public static class AuditActions
{
    public const string SystemSeed = "SYSTEM_SEED";
    public const string UserRegister = "USER_REGISTER";
    public const string UserLogin = "USER_LOGIN";
    public const string CourseCreated = "COURSE_CREATED";
    public const string CourseUpdated = "COURSE_UPDATED";
    public const string CourseDeleted = "COURSE_DELETED";
    public const string LgpdDataExport = "LGPD_DATA_EXPORT";
    public const string LgpdDataRectification = "LGPD_DATA_RECTIFICATION";
    public const string LgpdAnonymize = "LGPD_ANONYMIZE";
    public const string ReportCsvExport = "REPORT_CSV_EXPORT";
    public const string AdminBackupExport = "ADMIN_BACKUP_EXPORT";
}
