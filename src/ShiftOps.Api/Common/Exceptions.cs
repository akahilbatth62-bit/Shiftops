namespace ShiftOps.Api.Common;

// Services throw these instead of returning HTTP results. That keeps services free of
// web concerns; ExceptionHandlingMiddleware maps each type to the right status code.

/// <summary>Maps to 404 Not Found.</summary>
public class NotFoundException(string message) : Exception(message)
{
    public static NotFoundException For<T>(object id) => new($"{typeof(T).Name} with id '{id}' was not found.");
}

/// <summary>Maps to 409 Conflict: the request is valid but clashes with the current state (e.g. editing a submitted order).</summary>
public class ConflictException(string message) : Exception(message);

/// <summary>Maps to 422 Unprocessable Entity: well-formed input that breaks a business rule.</summary>
public class BusinessRuleException(string message) : Exception(message);

/// <summary>Maps to 401 Unauthorized.</summary>
public class AuthenticationFailedException(string message) : Exception(message);
