using System.Net;
using System.Text.Json.Serialization;
using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Core.Application.Results;

public class Result
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public IReadOnlyList<Error> Errors { get; }
    
    [JsonIgnore]
    public int StatusCode { get; protected set; }
    
    [JsonIgnore]
    public HttpStatusCode Status
    {
        get => (HttpStatusCode)StatusCode;
        set => StatusCode = (int)value;
    }
    
    public ProblemDetails? Fail { get; protected set; }

    protected Result(bool isSuccess, int statusCode, IEnumerable<Error>? errors = null)
    {
        IsSuccess = isSuccess;
        StatusCode = statusCode;
        Errors = errors?.ToList() ?? new List<Error>();

        if (isSuccess && Errors.Any())
            throw new InvalidOperationException("A successful result cannot have errors.");

        if (!isSuccess && !Errors.Any())
            throw new InvalidOperationException("A failed result must have at least one error.");

        // Convert errors to ProblemDetails if failed
        if (!isSuccess && Errors.Any())
        {
            Fail = ConvertErrorsToProblemDetails(Errors, statusCode);
        }
    }
    
    protected Result(bool isSuccess, int statusCode, ProblemDetails? problemDetails)
    {
        IsSuccess = isSuccess;
        StatusCode = statusCode;
        Fail = problemDetails;
        Errors = problemDetails != null 
            ? new List<Error> { Results.Error.Failure(problemDetails.Detail ?? problemDetails.Title ?? "An error occurred", "ERROR") }
            : new List<Error>();
    }

    #region Static Factory Methods - Success

    public static Result Success() 
        => new(true, (int)HttpStatusCode.OK);

    public static Result SuccessAsOk() 
        => new(true, (int)HttpStatusCode.OK);

    public static Result SuccessAsCreated() 
        => new(true, (int)HttpStatusCode.Created);

    public static Result SuccessAsNoContent() 
        => new(true, (int)HttpStatusCode.NoContent);

    public static Result SuccessWithStatusCode(int statusCode) 
        => new(true, statusCode);

    #endregion

    #region Static Factory Methods - Failure

    public static Result Failure(string message, string code = "GENERAL_FAILURE") 
        => new(false, (int)HttpStatusCode.BadRequest, new[] { Results.Error.Failure(message, code) });

    public static Result Failure(Error error) 
        => new(false, GetStatusCodeFromErrorType(error.Type), new[] { error });

    public static Result Failure(IEnumerable<Error> errors)
    {
        var errorList = errors.ToList();
        if (!errorList.Any())
            throw new ArgumentException("At least one error is required.", nameof(errors));

        var statusCode = GetStatusCodeFromErrorType(errorList.First().Type);
        return new(false, statusCode, errorList);
    }

    public static Result Failure(string message, string code, int statusCode) 
        => new(false, statusCode, new[] { Results.Error.Failure(message, code) });

    public static Result ValidationFailure(string message, string code = "VALIDATION_ERROR") 
        => new(false, (int)HttpStatusCode.UnprocessableEntity, new[] { Results.Error.Validation(message, code) });

    public static Result ValidationFailure(IEnumerable<Error> validationErrors)
    {
        var errorList = validationErrors.ToList();
        if (!errorList.Any())
            throw new ArgumentException("At least one validation error is required.", nameof(validationErrors));

        return new(false, (int)HttpStatusCode.UnprocessableEntity, errorList);
    }

    public static Result NotFound(string message, string code = "NOT_FOUND") 
        => new(false, (int)HttpStatusCode.NotFound, new[] { Results.Error.NotFound(message, code) });

    public static Result Unauthorized(string message, string code = "UNAUTHORIZED") 
        => new(false, (int)HttpStatusCode.Unauthorized, new[] { Results.Error.Unauthorized(message, code) });

    public static Result Forbidden(string message, string code = "FORBIDDEN") 
        => new(false, (int)HttpStatusCode.Forbidden, new[] { Results.Error.Forbidden(message, code) });

    public static Result Conflict(string message, string code = "CONFLICT") 
        => new(false, (int)HttpStatusCode.Conflict, new[] { Results.Error.Conflict(message, code) });

    public static Result Error(ProblemDetails problemDetails, HttpStatusCode status)
    {
        return new Result(false, (int)status, problemDetails);
    }

    public static Result Error(string title, string description, HttpStatusCode status)
    {
        var problemDetails = new ProblemDetails
        {
            Title = title,
            Detail = description,
            Status = (int)status
        };
        return new Result(false, (int)status, problemDetails);
    }

    public static Result Error(string title, HttpStatusCode status)
    {
        var problemDetails = new ProblemDetails
        {
            Title = title,
            Status = (int)status
        };
        return new Result(false, (int)status, problemDetails);
    }

    public static Result ErrorAsNotFound()
    {
        var problemDetails = new ProblemDetails
        {
            Title = "Not Found",
            Detail = "The requested resource was not found",
            Status = (int)HttpStatusCode.NotFound
        };
        return new Result(false, (int)HttpStatusCode.NotFound, problemDetails);
    }

    public static Result ErrorFromValidation(IDictionary<string, object?> errors)
    {
        var problemDetails = new ProblemDetails
        {
            Title = "Validation error(s) occurred",
            Detail = "Please check the errors property for more details",
            Status = (int)HttpStatusCode.BadRequest
        };

        if (problemDetails.Extensions == null)
            problemDetails.Extensions = new Dictionary<string, object?>();

        foreach (var error in errors)
        {
            problemDetails.Extensions[error.Key] = error.Value;
        }

        return new Result(false, (int)HttpStatusCode.BadRequest, problemDetails);
    }

    #endregion

    #region Railway-Oriented Programming Methods

    public Result Map(Action action)
    {
        if (IsFailure)
            return this;

        try
        {
            action();
            return this;
        }
        catch (Exception ex)
        {
            return Failure(ex.Message, "MAPPING_ERROR");
        }
    }

    public Result Bind(Func<Result> func)
    {
        if (IsFailure)
            return this;

        return func();
    }

    public TOutput Match<TOutput>(
        Func<TOutput> onSuccess,
        Func<IReadOnlyList<Error>, TOutput> onFailure)
    {
        return IsSuccess ? onSuccess() : onFailure(Errors);
    }

    public async Task<TOutput> MatchAsync<TOutput>(
        Func<Task<TOutput>> onSuccess,
        Func<IReadOnlyList<Error>, Task<TOutput>> onFailure)
    {
        return IsSuccess ? await onSuccess() : await onFailure(Errors);
    }

    #endregion

    #region Helper Methods

    private static int GetStatusCodeFromErrorType(ErrorType errorType)
    {
        return errorType switch
        {
            ErrorType.Validation => (int)HttpStatusCode.UnprocessableEntity,
            ErrorType.NotFound => (int)HttpStatusCode.NotFound,
            ErrorType.Unauthorized => (int)HttpStatusCode.Unauthorized,
            ErrorType.Forbidden => (int)HttpStatusCode.Forbidden,
            ErrorType.Conflict => (int)HttpStatusCode.Conflict,
            _ => (int)HttpStatusCode.BadRequest
        };
    }

    public string GetErrorMessage() 
        => string.Join("; ", Errors.Select(e => e.Message));

    public string GetErrorCodes() 
        => string.Join(", ", Errors.Select(e => e.Code));

    private static ProblemDetails ConvertErrorsToProblemDetails(IReadOnlyList<Error> errors, int statusCode)
    {
        var firstError = errors.First();
        var problemDetails = new ProblemDetails
        {
            Title = firstError.Message,
            Detail = errors.Count > 1 ? string.Join("; ", errors.Select(e => e.Message)) : firstError.Message,
            Status = statusCode
        };

        if (problemDetails.Extensions == null)
            problemDetails.Extensions = new Dictionary<string, object?>();

        if (errors.Count > 1)
        {
            problemDetails.Extensions["errors"] = errors.Select(e => new
            {
                code = e.Code,
                message = e.Message,
                type = e.Type.ToString()
            }).ToList();
        }
        else
        {
            problemDetails.Extensions["code"] = firstError.Code;
        }

        return problemDetails;
    }

    #endregion

    public override string ToString()
    {
        if (IsSuccess)
            return $"Success (StatusCode: {StatusCode})";

        return $"Failure (StatusCode: {StatusCode}): {GetErrorMessage()}";
    }
}

