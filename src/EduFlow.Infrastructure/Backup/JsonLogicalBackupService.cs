using System.Text.Json;
using EduFlow.Application.Interfaces;
using EduFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduFlow.Infrastructure.Backup;

public sealed class JsonLogicalBackupService(EduFlowDbContext db, IDataMasker dataMasker) : ILogicalBackupService
{
    public async Task<string> ExportDatabaseAsJsonAsync(bool anonymizePii = false, CancellationToken ct = default)
    {
        var usersRaw = await db.Users.AsNoTracking()
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.Email,
                Role = u.Role.ToString(),
                u.Points,
                u.Badges,
                u.IsActive,
                u.PrivacyPolicyAcceptedAt,
                u.CreatedAt,
                u.AnonymizedAt
            })
            .ToListAsync(ct);

        var users = usersRaw.Select(u => new
        {
            u.Id,
            FullName = anonymizePii ? $"Titular-{u.Id.ToString("N")[..8]}" : u.FullName,
            Email = anonymizePii ? dataMasker.MaskEmail(u.Email) : u.Email,
            u.Role,
            u.Points,
            u.Badges,
            u.IsActive,
            u.PrivacyPolicyAcceptedAt,
            u.CreatedAt,
            u.AnonymizedAt
        }).ToList();

        var courses = await db.Courses.AsNoTracking()
            .AsSplitQuery()
            .Include(c => c.Modules).ThenInclude(m => m.Lessons)
            .Include(c => c.Quizzes).ThenInclude(q => q.Questions)
            .ToListAsync(ct);

        var enrollments = await db.Enrollments.AsNoTracking().ToListAsync(ct);
        var quizAttempts = await db.QuizAttempts.AsNoTracking().ToListAsync(ct);
        var auditLogs = await db.AuditLogs.AsNoTracking()
            .OrderByDescending(l => l.OccurredAt)
            .Take(500)
            .ToListAsync(ct);

        var snapshot = new
        {
            ExportedAtUtc = DateTime.UtcNow,
            Version = "1.1",
            PiiAnonymized = anonymizePii,
            Users = users,
            Courses = courses,
            Enrollments = enrollments,
            QuizAttempts = quizAttempts,
            AuditLogs = auditLogs
        };

        return JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true });
    }
}
