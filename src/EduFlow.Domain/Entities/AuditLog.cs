using EduFlow.Domain.Exceptions;

namespace EduFlow.Domain.Entities;

public class AuditLog
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid? UserId { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string EntityName { get; private set; } = string.Empty;
    public string EntityId { get; private set; } = string.Empty;
    public string MaskedPayload { get; private set; } = string.Empty;
    public string IpAddress { get; private set; } = "127.0.0.1";
    public DateTime OccurredAt { get; private set; } = DateTime.UtcNow;

    private AuditLog() { }

    public AuditLog(Guid? userId, string action, string entityName, string entityId, string maskedPayload, string ipAddress)
    {
        if (string.IsNullOrWhiteSpace(action))
            throw new DomainException("A ação de auditoria é obrigatória.");
        if (string.IsNullOrWhiteSpace(entityName))
            throw new DomainException("O nome da entidade auditada é obrigatório.");

        UserId = userId;
        Action = action.Trim();
        EntityName = entityName.Trim();
        EntityId = string.IsNullOrWhiteSpace(entityId) ? "-" : entityId.Trim();
        MaskedPayload = string.IsNullOrWhiteSpace(maskedPayload) ? "{}" : maskedPayload;
        IpAddress = string.IsNullOrWhiteSpace(ipAddress) ? "127.0.0.1" : ipAddress.Trim();
    }
}
