namespace ShipFlow.Domain.Exceptions;

public abstract class ShipFlowException : Exception
{
    public string ErrorCode { get; }
    public int HttpStatusCode { get; }

    protected ShipFlowException(string message, string errorCode, int httpStatusCode)
        : base(message)
    {
        ErrorCode = errorCode;
        HttpStatusCode = httpStatusCode;
    }
}

public sealed class ValidationDomainException : ShipFlowException
{
    public ValidationDomainException(string message, string errorCode = "VALIDATION_ERROR")
        : base(message, errorCode, 400) { }
}

public sealed class UnauthorizedDomainException : ShipFlowException
{
    public UnauthorizedDomainException(string message, string errorCode = "UNAUTHORIZED")
        : base(message, errorCode, 401) { }
}

public sealed class ForbiddenDomainException : ShipFlowException
{
    public ForbiddenDomainException(string message, string errorCode = "FORBIDDEN")
        : base(message, errorCode, 403) { }
}

public sealed class TenantIsolationException : ShipFlowException
{
    public TenantIsolationException(string message = "Cross-tenant data access or mutation is prohibited.")
        : base(message, "TENANT_ISOLATION_VIOLATION", 403) { }
}

public sealed class BranchAuthorizationException : ShipFlowException
{
    public BranchAuthorizationException(string message = "User is not authorized for the target branch operation.")
        : base(message, "BRANCH_AUTHORIZATION_DENIED", 403) { }
}

public sealed class NotFoundDomainException : ShipFlowException
{
    public NotFoundDomainException(string message, string errorCode = "NOT_FOUND")
        : base(message, errorCode, 404) { }
}

public sealed class InvalidStateTransitionException : ShipFlowException
{
    public InvalidStateTransitionException(string message)
        : base(message, "INVALID_STATE_TRANSITION", 409) { }
}

public sealed class ConflictDomainException : ShipFlowException
{
    public ConflictDomainException(string message, string errorCode = "CONFLICT")
        : base(message, errorCode, 409) { }
}
