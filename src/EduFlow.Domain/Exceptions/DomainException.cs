namespace EduFlow.Domain.Exceptions;

public class DomainException(string message) : ArgumentException(message);

public sealed class ResourceNotFoundException(string message) : Exception(message);

public sealed class ForbiddenAccessException(string message) : Exception(message);

public sealed class DomainConflictException(string message) : Exception(message);
