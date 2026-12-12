using System.Security.Claims;
using System.Text.Json;
using EduFlow.Application.DTOs;
using EduFlow.Application.Interfaces;
using EduFlow.Domain.Entities;
using EduFlow.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduFlow.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    IEduFlowRepository repo,
    IPasswordHasher hasher,
    IJwtTokenService jwt,
    IDataMasker masker) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var existing = await repo.GetUserByEmailAsync(request.Email, ct);
        if (existing is not null)
            return Conflict(new { error = "Já existe um usuário cadastrado com este e-mail." });

        var role = User.IsInRole("Admin") ? request.Role : UserRole.Student;
        var user = new User(request.FullName, request.Email, hasher.Hash(request.Password), role);

        await repo.AddUserAsync(user, ct);
        await repo.AddAuditLogAsync(new AuditLog(
            user.Id, "USER_REGISTER", "User", user.Id.ToString(),
            masker.MaskPayload(JsonSerializer.Serialize(new { email = masker.MaskEmail(user.Email), role = role.ToString() })),
            HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1"), ct);
        await repo.SaveChangesAsync(ct);

        var token = jwt.GenerateToken(user);
        return Created("", new AuthResponse(token, user.Id, user.FullName, user.Email, user.Role.ToString(), user.Points, user.Badges));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var user = await repo.GetUserByEmailAsync(request.Email, ct);
        if (user is null || !user.IsActive || !hasher.Verify(request.Password, user.PasswordHash))
            return Unauthorized(new { error = "Credenciais inválidas ou conta inativa." });

        var token = jwt.GenerateToken(user);
        await repo.AddAuditLogAsync(new AuditLog(
            user.Id, "USER_LOGIN", "User", user.Id.ToString(),
            $"{{\"email\":\"{masker.MaskEmail(user.Email)}\"}}",
            HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1"), ct);
        await repo.SaveChangesAsync(ct);

        return Ok(new AuthResponse(token, user.Id, user.FullName, user.Email, user.Role.ToString(), user.Points, user.Badges));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await repo.GetUserByIdAsync(userId, ct);
        if (user is null) return NotFound();

        return Ok(new
        {
            user.Id,
            user.FullName,
            user.Email,
            Role = user.Role.ToString(),
            user.Points,
            user.Badges,
            user.CreatedAt
        });
    }
}
