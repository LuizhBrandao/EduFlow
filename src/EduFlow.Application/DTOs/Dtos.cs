using EduFlow.Domain.Enums;

namespace EduFlow.Application.DTOs;

public sealed record RegisterRequest(string FullName, string Email, string Password, UserRole Role = UserRole.Student);
public sealed record LoginRequest(string Email, string Password);
public sealed record AuthResponse(string Token, Guid UserId, string FullName, string Email, string Role, int Points, List<string> Badges);

public sealed record CreateCourseRequest(string Title, string Description, string Category, int WorkloadHours, bool IsPublished = true);
public sealed record CreateModuleRequest(string Title, int OrderIndex);
public sealed record CreateLessonRequest(string Title, string ContentMarkdown, int OrderIndex, int DurationMinutes, string? VideoUrl = null);

public sealed record EnrollRequest(Guid CourseId);
public sealed record CreateQuizRequest(string Title, decimal PassingScore, List<CreateQuizQuestionRequest> Questions);
public sealed record CreateQuizQuestionRequest(string Statement, List<string> Options, int CorrectOptionIndex, decimal Weight = 1m);
public sealed record SubmitQuizRequest(List<int> SelectedOptionIndices);
