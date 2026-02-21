namespace Core.Application.Results;

public class Error(string message, string code, ErrorType type = ErrorType.Failure, Dictionary<string, object>? metadata = null)
{
    public string Code { get; } = code;
    public string Message { get; } = message;
    public ErrorType Type { get; } = type;
    public Dictionary<string, object>? Metadata { get; } = metadata;

    public static Error Failure(string message, string code = "GENERAL_FAILURE") 
        => new(message, code, ErrorType.Failure);

    public static Error Validation(string message, string code = "VALIDATION_ERROR") 
        => new(message, code, ErrorType.Validation);

    public static Error NotFound(string message, string code = "NOT_FOUND") 
        => new(message, code, ErrorType.NotFound);

    public static Error Unauthorized(string message, string code = "UNAUTHORIZED") 
        => new(message, code, ErrorType.Unauthorized);

    public static Error Forbidden(string message, string code = "FORBIDDEN") 
        => new(message, code, ErrorType.Forbidden);

    public static Error Conflict(string message, string code = "CONFLICT") 
        => new(message, code, ErrorType.Conflict);

    public override string ToString() => $"[{Code}] {Message}";
}

public enum ErrorType
{
    Failure,
    Validation,
    NotFound,
    Unauthorized,
    Forbidden,
    Conflict
}







