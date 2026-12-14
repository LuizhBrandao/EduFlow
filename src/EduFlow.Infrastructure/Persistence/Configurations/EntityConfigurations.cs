using System.Text.Json;
using EduFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EduFlow.Infrastructure.Persistence.Configurations;

internal static class EfValueConverters
{
    public static readonly ValueConverter<IReadOnlyList<string>, string> ReadOnlyStringListConverter = new(
        v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
        v => (IReadOnlyList<string>)(JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>()));

    public static readonly ValueComparer<IReadOnlyList<string>> ReadOnlyStringListComparer = new(
        (c1, c2) => c1 != null && c2 != null && c1.SequenceEqual(c2),
        c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
        c => c.ToList());

    public static readonly ValueConverter<List<string>, string> StringListConverter = new(
        v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
        v => JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>());

    public static readonly ValueComparer<List<string>> StringListComparer = new(
        (c1, c2) => c1 != null && c2 != null && c1.SequenceEqual(c2),
        c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
        c => c.ToList());

    public static readonly ValueConverter<List<Guid>, string> GuidListConverter = new(
        v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
        v => JsonSerializer.Deserialize<List<Guid>>(v, (JsonSerializerOptions?)null) ?? new List<Guid>());

    public static readonly ValueComparer<List<Guid>> GuidListComparer = new(
        (c1, c2) => c1 != null && c2 != null && c1.SequenceEqual(c2),
        c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
        c => c.ToList());
}

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.Email).IsUnique();
        builder.Property(x => x.FullName).HasMaxLength(160).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(160).IsRequired();
        builder.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
        builder.Property(x => x.SecurityStamp).HasMaxLength(64).IsRequired();

        builder.Ignore(x => x.Badges);
        builder.Property<List<string>>("_badges")
            .HasColumnName("Badges")
            .HasConversion(EfValueConverters.StringListConverter)
            .Metadata.SetValueComparer(EfValueConverters.StringListComparer);
    }
}

public sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("Courses");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.IsPublished, x.CreatedAt });
        builder.HasIndex(x => x.InstructorId);
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.Category).HasMaxLength(100).IsRequired();

        builder.HasMany(x => x.Modules)
            .WithOne()
            .HasForeignKey(m => m.CourseId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Modules).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(x => x.Quizzes)
            .WithOne()
            .HasForeignKey(q => q.CourseId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Quizzes).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class ModuleConfiguration : IEntityTypeConfiguration<Module>
{
    public void Configure(EntityTypeBuilder<Module> builder)
    {
        builder.ToTable("Modules");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.CourseId, x.OrderIndex });
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();

        builder.HasMany(x => x.Lessons)
            .WithOne()
            .HasForeignKey(l => l.ModuleId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Lessons).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class LessonConfiguration : IEntityTypeConfiguration<Lesson>
{
    public void Configure(EntityTypeBuilder<Lesson> builder)
    {
        builder.ToTable("Lessons");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.ModuleId, x.OrderIndex });
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.ContentMarkdown).HasMaxLength(50000).IsRequired();
        builder.Property(x => x.VideoUrl).HasMaxLength(1000);
    }
}

public sealed class QuizConfiguration : IEntityTypeConfiguration<Quiz>
{
    public void Configure(EntityTypeBuilder<Quiz> builder)
    {
        builder.ToTable("Quizzes");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.CourseId);
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.PassingScore).HasPrecision(5, 2).IsRequired();

        builder.HasMany(x => x.Questions)
            .WithOne()
            .HasForeignKey(q => q.QuizId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Questions).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class QuizQuestionConfiguration : IEntityTypeConfiguration<QuizQuestion>
{
    public void Configure(EntityTypeBuilder<QuizQuestion> builder)
    {
        builder.ToTable("QuizQuestions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Statement).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.Weight).HasPrecision(6, 2).IsRequired();

        builder.Ignore(x => x.Options);
        builder.Property<List<string>>("_options")
            .HasColumnName("Options")
            .HasConversion(EfValueConverters.StringListConverter)
            .Metadata.SetValueComparer(EfValueConverters.StringListComparer);
    }
}

public sealed class QuizAttemptConfiguration : IEntityTypeConfiguration<QuizAttempt>
{
    public void Configure(EntityTypeBuilder<QuizAttempt> builder)
    {
        builder.ToTable("QuizAttempts");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.StudentId, x.QuizId, x.Passed });
        builder.Property(x => x.Score).HasPrecision(5, 2).IsRequired();
    }
}

public sealed class EnrollmentConfiguration : IEntityTypeConfiguration<Enrollment>
{
    public void Configure(EntityTypeBuilder<Enrollment> builder)
    {
        builder.ToTable("Enrollments");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.StudentId, x.CourseId }).IsUnique();
        builder.HasIndex(x => x.CourseId);
        builder.Property(x => x.ProgressPercent).HasPrecision(5, 2).IsRequired();
        builder.Property(x => x.CertificateCode).HasMaxLength(64);

        builder.Ignore(x => x.CompletedLessonIds);
        builder.Property<List<Guid>>("_completedLessonIds")
            .HasColumnName("CompletedLessonIds")
            .HasConversion(EfValueConverters.GuidListConverter)
            .Metadata.SetValueComparer(EfValueConverters.GuidListComparer);
    }
}

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.OccurredAt);
        builder.Property(x => x.Action).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityId).HasMaxLength(100).IsRequired();
        builder.Property(x => x.IpAddress).HasMaxLength(64).IsRequired();
        builder.Property(x => x.MaskedPayload).HasMaxLength(8000).IsRequired();
    }
}
