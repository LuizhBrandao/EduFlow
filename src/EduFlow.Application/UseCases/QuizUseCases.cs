using EduFlow.Application.DTOs;
using EduFlow.Application.Interfaces;
using EduFlow.Application.Plugins;
using EduFlow.Domain.Entities;
using EduFlow.Domain.Enums;
using EduFlow.Domain.Exceptions;
using EduFlow.Domain.Plugins;
using Microsoft.Extensions.Logging;

namespace EduFlow.Application.UseCases;

public sealed class QuizUseCases(
    IQuizRepository quizRepository,
    ICourseRepository courseRepository,
    IEnrollmentRepository enrollmentRepository,
    IUnitOfWork unitOfWork,
    PluginDispatcher pluginDispatcher,
    CourseUseCases courseUseCases,
    ILogger<QuizUseCases> logger)
{
    public async Task<IReadOnlyList<QuizPublicDto>> GetQuizzesByCourseAsync(
        Guid courseId,
        Guid currentUserId,
        bool isAdmin,
        bool isInstructor,
        CancellationToken ct = default)
    {
        var course = await courseRepository.GetCourseWithDetailsReadOnlyAsync(courseId, ct)
            ?? throw new ResourceNotFoundException("Curso não encontrado.");

        bool isCourseOwner = isInstructor && course.InstructorId == currentUserId;
        if (!course.IsPublished && !isAdmin && !isCourseOwner)
            throw new ResourceNotFoundException("Curso não encontrado.");

        if (!isAdmin && !isCourseOwner)
        {
            var enrollment = await enrollmentRepository.GetEnrollmentAsync(currentUserId, courseId, ct);
            if (enrollment is null)
                throw new ForbiddenAccessException("É necessário estar matriculado no curso para acessar suas avaliações.");
        }

        var quizzes = await quizRepository.GetQuizzesByCourseAsync(courseId, ct);
        return quizzes.Select(q => new QuizPublicDto(
            q.Id,
            q.Title,
            q.PassingScore,
            q.Questions.Select(qq => new QuizQuestionPublicDto(qq.Id, qq.Statement, qq.Options)).ToList()
        )).ToList();
    }

    public async Task<QuizPublicDto> CreateQuizAsync(
        Guid courseId,
        CreateQuizRequest request,
        Guid currentUserId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        var course = await courseRepository.GetCourseWithDetailsAsync(courseId, ct)
            ?? throw new ResourceNotFoundException("Curso não encontrado.");

        if (!isAdmin && course.InstructorId != currentUserId)
            throw new ForbiddenAccessException("Você não possui permissão para cadastrar avaliações no curso de outro instrutor.");

        var quiz = new Quiz(courseId, request.Title, request.PassingScore);
        foreach (var q in request.Questions)
        {
            quiz.AddQuestion(q.Statement, q.Options, q.CorrectOptionIndex, q.Weight);
        }

        await quizRepository.AddQuizAsync(quiz, ct);
        await unitOfWork.SaveChangesAsync(ct);
        courseUseCases.InvalidateCourseCaches(course.Id, course.InstructorId);

        logger.LogInformation("Quiz {QuizId} criado para o curso {CourseId}", quiz.Id, courseId);

        return new QuizPublicDto(
            quiz.Id,
            quiz.Title,
            quiz.PassingScore,
            quiz.Questions.Select(qq => new QuizQuestionPublicDto(qq.Id, qq.Statement, qq.Options)).ToList());
    }

    public async Task<QuizAttemptResultDto> SubmitAttemptAsync(
        Guid quizId,
        SubmitQuizRequest request,
        Guid studentId,
        bool isAdmin,
        bool isInstructor,
        CancellationToken ct = default)
    {
        var quiz = await quizRepository.GetQuizWithQuestionsAsync(quizId, ct)
            ?? throw new ResourceNotFoundException("Avaliação não encontrada.");

        var course = await courseRepository.GetCourseWithDetailsReadOnlyAsync(quiz.CourseId, ct)
            ?? throw new ResourceNotFoundException("Curso associado à avaliação não encontrado.");

        bool isCourseOwner = isInstructor && course.InstructorId == studentId;
        if (!course.IsPublished && !isAdmin && !isCourseOwner)
            throw new ResourceNotFoundException("Curso indisponível para submissão de avaliação.");

        if (!isAdmin && !isCourseOwner)
        {
            var enrollment = await enrollmentRepository.GetEnrollmentAsync(studentId, quiz.CourseId, ct);
            if (enrollment is null || enrollment.Status == EnrollmentStatus.Cancelled)
                throw new ForbiddenAccessException("É necessário possuir matrícula ativa no curso para submeter esta avaliação.");
        }

        bool alreadyPassedBefore = await quizRepository.HasPassedQuizAttemptAsync(studentId, quizId, ct);

        var (score, passed, correctCount) = quiz.Evaluate(request.SelectedOptionIndices);
        var attempt = new QuizAttempt(quizId, studentId, score, passed);

        await quizRepository.AddQuizAttemptAsync(attempt, ct);

        var pluginResults = new List<PluginExecutionResult>();
        if (passed && !alreadyPassedBefore)
        {
            pluginResults = await pluginDispatcher.DispatchAsync(
                new AvaPluginContext(AvaEventType.QuizPassed, studentId, quiz.CourseId, QuizScore: score),
                ct,
                autoSave: false);
        }

        // Commit único e atômico (Unit of Work): tentativa + pontos/badge (apenas na 1ª aprovação, impedindo farm de pontos)
        await unitOfWork.SaveChangesAsync(ct);

        return new QuizAttemptResultDto(
            attempt.Id,
            score,
            passed,
            correctCount,
            quiz.Questions.Count,
            pluginResults);
    }
}
