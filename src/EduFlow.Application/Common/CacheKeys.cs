namespace EduFlow.Application.Common;

public static class CacheKeys
{
    public const string PublishedCatalog = "courses:catalog:published";
    public const string AllCatalog = "courses:catalog:all";
    public const string LoadedPlugins = "plugins:loaded";

    public static string InstructorCatalog(Guid instructorId) => $"courses:catalog:instructor:{instructorId:N}";
    public static string CourseDetailPublic(Guid courseId) => $"courses:detail:public:{courseId:N}";
    public static string CourseDetailFull(Guid courseId) => $"courses:detail:full:{courseId:N}";
}
