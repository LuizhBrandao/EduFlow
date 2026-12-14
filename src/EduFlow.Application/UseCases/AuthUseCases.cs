using System.Text.Json;
using EduFlow.Application.DTOs;
using EduFlow.Application.Interfaces;
using EduFlow.Domain.Entities;
using EduFlow.Domain.Enums;
using EduFlow.Domain.Exceptions;
using EduFlow.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace EduFlow.Application.UseCases;

public sealed class AuthUseCases(
    IUserRepository userRepository,
    IAuditLogRepository auditLogRepository,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    IJwtTokenService jwtTokenService,
    IDataMasker dataMasker,
    ILogger<AuthUseCases> logger)
{
    public async Task<AuthResponse> RegisterAsync(
        RegisterRequest request,
        bool callerIsAdmin,
        string ipAddress,
        CancellationToken ct = default)
    {
        var existing = await userRepository.GetUserByEmailAsync(request.Email, ct);
        if (existing is not null)
            throw new DomainConflictException("Já existe um usuário cadastrado com este e-mail.");

        var assignedRole = callerIsAdmin ? request.Role : UserRole.Student;
        var user = new User(request.FullName, request.Email, passwordHasher.Hash(request.Password), assignedRole);

        await userRepository.AddUserAsync(user, ct);
        await auditLogRepository.AddAuditLogAsync(new AuditLog(
            user.Id,
            AuditActions.UserRegister,
            nameof(User),
            user.Id.ToString(),
            dataMasker.MaskPayload(JsonSerializer.Serialize(new
            {
                emailMasked = dataMasker.MaskEmail(user.Email),
                role = assignedRole.ToString()
            })),
            ipAddress), ct);

        await unitOfWork.SaveChangesAsync(ct);

        logger.LogInformation("Novo usuário registrado com ID {UserId} e perfil {Role}", user.Id, assignedRole);

        var token = jwtTokenService.GenerateToken(user);
        return new AuthResponse(token, user.Id, user.FullName, user.Email, user.Role.ToString(), user.Points, user.Badges);
    }

    public async Task<AuthResponse?> LoginAsync(
        LoginRequest request,
        string ipAddress,
        CancellationToken ct = default)
    {
        var user = await userRepository.GetUserByEmailAsync(request.Email, ct);
        if (user is null || !user.IsActive || !passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            logger.LogWarning("Tentativa de login falhou para o e-mail mascarado {MaskedEmail}", dataMasker.MaskEmail(request.Email));
            return null;
        }

        var token = jwtTokenService.GenerateToken(user);
        await auditLogRepository.AddAuditLogAsync(new AuditLog(
            user.Id,
            AuditActions.UserLogin,
            nameof(User),
            user.Id.ToString(),
            JsonSerializer.Serialize(new { emailMasked = dataMasker.MaskEmail(user.Email) }),
            ipAddress), ct);

        await unitOfWork.SaveChangesAsync(ct);

        logger.LogInformation("Autenticação bem-sucedida para o usuário {UserId}", user.Id);
        return new AuthResponse(token, user.Id, user.FullName, user.Email, user.Role.ToString(), user.Points, user.Badges);
    }

    public async Task<UserProfileResponse> GetProfileAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await userRepository.GetUserByIdAsync(userId, ct);
        if (user is null || !user.IsActive)
            throw new ResourceNotFoundException("Perfil de usuário não encontrado ou inativo.");

        return new UserProfileResponse(
            user.Id,
            user.FullName,
            user.Email,
            user.Role.ToString(),
            user.Points,
            user.Badges,
            user.CreatedAt,
            user.PrivacyPolicyAcceptedAt);
    }
}
