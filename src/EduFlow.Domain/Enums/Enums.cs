namespace EduFlow.Domain.Enums;

public enum UserRole
{
    Student = 1,
    Instructor = 2,
    Admin = 3
}

public enum EnrollmentStatus
{
    Active = 1,
    Completed = 2,
    Cancelled = 3
}

public enum AvaEventType
{
    LessonCompleted = 1,
    QuizPassed = 2,
    CourseCompleted = 3
}
