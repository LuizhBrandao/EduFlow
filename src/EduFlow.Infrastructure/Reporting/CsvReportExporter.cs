using System.Globalization;
using System.Text;
using EduFlow.Application.Interfaces;

namespace EduFlow.Infrastructure.Reporting;

public sealed class CsvReportExporter : ICsvExporter
{
    private static readonly char[] FormulaTriggerChars = ['=', '+', '-', '@', '\t', '\r'];

    public byte[] ExportCourseReportCsv(
        IEnumerable<(string StudentName, string EmailMasked, string Status, decimal ProgressPercent, string? CertificateCode)> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Aluno;Email (LGPD);Status;Progresso (%);Certificado");

        foreach (var r in rows)
        {
            var student = SanitizeCsvCell(r.StudentName);
            var email = SanitizeCsvCell(r.EmailMasked);
            var status = SanitizeCsvCell(r.Status);
            var progress = r.ProgressPercent.ToString("F2", CultureInfo.InvariantCulture);
            var cert = SanitizeCsvCell(r.CertificateCode ?? "Pendente");

            sb.AppendLine($"{student};{email};{status};{progress};{cert}");
        }

        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    private static string SanitizeCsvCell(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var normalized = value.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ').Trim();
        if (normalized.Length == 0)
            return string.Empty;

        // Prevenção OWASP A03 / CWE-1236 (CSV Formula Injection em Excel / Calc)
        if (FormulaTriggerChars.Contains(normalized[0]))
        {
            normalized = $"'{normalized}";
        }

        if (normalized.Contains(';') || normalized.Contains('"') || normalized.StartsWith('\''))
        {
            return $"\"{normalized.Replace("\"", "\"\"")}\"";
        }

        return normalized;
    }
}
