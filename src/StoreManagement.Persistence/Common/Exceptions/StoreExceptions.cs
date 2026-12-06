namespace StoreManagement.Persistence.Common.Exceptions;

public abstract class StoreDomainException : Exception
{
    protected StoreDomainException(string message, string errorCode, Exception? innerException = null)
        : base(message, innerException)
    {
        ErrorCode = errorCode;
    }

    public string ErrorCode { get; }
}

public sealed class EntityNotFoundException : StoreDomainException
{
    public EntityNotFoundException(string entityName, object key)
        : base($"{entityName} ({key}) was not found.", "NOT_FOUND")
    {
    }
}

public sealed class ValidationException : StoreDomainException
{
    public ValidationException(string message)
        : base(message, "VALIDATION_ERROR")
    {
    }
}

public sealed class InsufficientStockException : StoreDomainException
{
    public InsufficientStockException(string productName, decimal available, decimal requested)
        : base($"Insufficient stock for '{productName}'. Available: {available:N2}, Requested: {requested:N2}.", "INSUFFICIENT_STOCK")
    {
    }
}

public sealed class CreditLimitExceededException : StoreDomainException
{
    public CreditLimitExceededException(string customerName, decimal limit, decimal projectedBalance)
        : base($"Credit limit exceeded for '{customerName}'. Limit: {limit:N2}, Projected Balance: {projectedBalance:N2}.", "CREDIT_LIMIT_EXCEEDED")
    {
    }
}

public sealed class ConcurrencyConflictException : StoreDomainException
{
    public ConcurrencyConflictException(string entityName, Exception? inner = null)
        : base($"The record for '{entityName}' was modified by another operation. Please refresh and try again.", "CONCURRENCY_CONFLICT", inner)
    {
    }
}

public sealed class UnauthorizedActionException : StoreDomainException
{
    public UnauthorizedActionException(string actionName)
        : base($"Current user is not authorized to perform '{actionName}'.", "UNAUTHORIZED")
    {
    }
}
