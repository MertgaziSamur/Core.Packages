using System.Net;
using System.Text.Json.Serialization;
using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Core.Application.Results;

public class Result<T> : Result
{
    private readonly T? value;

    public T? Data
    {
        get => IsSuccess ? value : default;
    }

    public T Value
    {
        get
        {
            if (IsFailure)
                throw new InvalidOperationException("Cannot access Value on a failed result.");
            
            return value!;
        }
    }

    [JsonIgnore]
    public string? UrlAsCreated { get; private set; }

    private Result(T val, bool isSuccess, int statusCode, IEnumerable<Error>? errors = null, string? urlAsCreated = null)
        : base(isSuccess, statusCode, errors)
    {
        value = val;
        UrlAsCreated = urlAsCreated;
    }

    private Result(T val, bool isSuccess, int statusCode, ProblemDetails? problemDetails, string? urlAsCreated = null)
        : base(isSuccess, statusCode, problemDetails)
    {
        value = val;
        UrlAsCreated = urlAsCreated;
    }

    #region Static Factory Methods - Success

    public static Result<T> Success(T value) 
        => new(value, true, (int)HttpStatusCode.OK);

    public static Result<T> SuccessAsOk(T value) 
        => new(value, true, (int)HttpStatusCode.OK);

    public static Result<T> SuccessAsCreated(T value) 
        => new(value, true, (int)HttpStatusCode.Created);

    public static Result<T> SuccessAsCreated(T value, string url) 
        => new(value, true, (int)HttpStatusCode.Created, errors: null, urlAsCreated: url);

    public static Result<T> SuccessWithStatusCode(T value, int statusCode) 
        => new(value, true, statusCode);

    #endregion

    #region Static Factory Methods - Failure

    public new static Result<T> Failure(string message, string code = "GENERAL_FAILURE") 
        => new(default!, false, (int)HttpStatusCode.BadRequest, new[] { Results.Error.Failure(message, code) });

    public new static Result<T> Failure(Error error) 
        => new(default!, false, GetStatusCodeFromErrorType(error.Type), new[] { error });

    public new static Result<T> Failure(IEnumerable<Error> errors)
    {
        var errorList = errors.ToList();
        if (!errorList.Any())
            throw new ArgumentException("At least one error is required.", nameof(errors));

        var statusCode = GetStatusCodeFromErrorType(errorList.First().Type);
        return new(default!, false, statusCode, errorList);
    }

    public new static Result<T> Failure(string message, string code, int statusCode) 
        => new(default!, false, statusCode, new[] { Results.Error.Failure(message, code) });

    public new static Result<T> ValidationFailure(string message, string code = "VALIDATION_ERROR") 
        => new(default!, false, (int)HttpStatusCode.UnprocessableEntity, new[] { Results.Error.Validation(message, code) });

    public new static Result<T> ValidationFailure(IEnumerable<Error> validationErrors)
    {
        var errorList = validationErrors.ToList();
        if (!errorList.Any())
            throw new ArgumentException("At least one validation error is required.", nameof(validationErrors));

        return new(default!, false, (int)HttpStatusCode.UnprocessableEntity, errorList);
    }

    public new static Result<T> NotFound(string message, string code = "NOT_FOUND") 
        => new(default!, false, (int)HttpStatusCode.NotFound, new[] { Results.Error.NotFound(message, code) });

    public new static Result<T> Unauthorized(string message, string code = "UNAUTHORIZED") 
        => new(default!, false, (int)HttpStatusCode.Unauthorized, new[] { Results.Error.Unauthorized(message, code) });

    public new static Result<T> Forbidden(string message, string code = "FORBIDDEN") 
        => new(default!, false, (int)HttpStatusCode.Forbidden, new[] { Results.Error.Forbidden(message, code) });

    public new static Result<T> Conflict(string message, string code = "CONFLICT") 
        => new(default!, false, (int)HttpStatusCode.Conflict, new[] { Results.Error.Conflict(message, code) });

    public new static Result<T> Error(ProblemDetails problemDetails, HttpStatusCode status)
    {
        return new Result<T>(default!, false, (int)status, problemDetails);
    }

    public new static Result<T> Error(string title, string description, HttpStatusCode status)
    {
        var problemDetails = new ProblemDetails
        {
            Title = title,
            Detail = description,
            Status = (int)status
        };
        return new Result<T>(default!, false, (int)status, problemDetails);
    }

    public new static Result<T> Error(string title, HttpStatusCode status)
    {
        var problemDetails = new ProblemDetails
        {
            Title = title,
            Status = (int)status
        };
        return new Result<T>(default!, false, (int)status, problemDetails);
    }

    public static Result<T> ErrorFromProblemDetails(ProblemDetails problemDetails)
    {
        var statusCode = problemDetails.Status ?? (int)HttpStatusCode.BadRequest;
        return new Result<T>(default!, false, statusCode, problemDetails);
    }

    public new static Result<T> ErrorFromValidation(IDictionary<string, object?> errors)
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

        return new Result<T>(default!, false, (int)HttpStatusCode.BadRequest, problemDetails);
    }

    #endregion

    #region Railway-Oriented Programming Methods

    public Result<TNew> Map<TNew>(Func<T, TNew> mapper)
    {
        if (IsFailure)
            return Result<TNew>.Failure(Errors);

        try
        {
            var newValue = mapper(Value);
            return Result<TNew>.SuccessWithStatusCode(newValue, StatusCode);
        }
        catch (Exception ex)
        {
            return Result<TNew>.Failure(ex.Message, "MAPPING_ERROR");
        }
    }

    public async Task<Result<TNew>> MapAsync<TNew>(Func<T, Task<TNew>> mapper)
    {
        if (IsFailure)
            return Result<TNew>.Failure(Errors);

        try
        {
            var newValue = await mapper(Value);
            return Result<TNew>.SuccessWithStatusCode(newValue, StatusCode);
        }
        catch (Exception ex)
        {
            return Result<TNew>.Failure(ex.Message, "MAPPING_ERROR");
        }
    }

    public Result<TNew> Bind<TNew>(Func<T, Result<TNew>> func)
    {
        if (IsFailure)
            return Result<TNew>.Failure(Errors);

        return func(Value);
    }

    public async Task<Result<TNew>> BindAsync<TNew>(Func<T, Task<Result<TNew>>> func)
    {
        if (IsFailure)
            return Result<TNew>.Failure(Errors);

        return await func(Value);
    }

    public TOutput Match<TOutput>(
        Func<T, TOutput> onSuccess,
        Func<IReadOnlyList<Error>, TOutput> onFailure)
    {
        return IsSuccess ? onSuccess(Value) : onFailure(Errors);
    }

    public async Task<TOutput> MatchAsync<TOutput>(
        Func<T, Task<TOutput>> onSuccess,
        Func<IReadOnlyList<Error>, Task<TOutput>> onFailure)
    {
        return IsSuccess ? await onSuccess(Value) : await onFailure(Errors);
    }

    public Result ToNonGenericResult()
    {
        return IsSuccess
            ? Result.SuccessWithStatusCode(StatusCode)
            : Result.Failure(Errors);
    }

    #endregion

    #region Implicit Operators (Optional)

    public static implicit operator Result<T>(T value) 
        => Success(value);

    public static implicit operator Result<T>(Error error) 
        => Failure(error);

    public static implicit operator Result<T>(Error[] errors) 
        => Failure(errors);

    public static implicit operator Result<T>(List<Error> errors) 
        => Failure(errors);

    #endregion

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

    public override string ToString()
    {
        if (IsSuccess)
            return $"Success (StatusCode: {StatusCode}, Value: {Value})";

        return $"Failure (StatusCode: {StatusCode}): {GetErrorMessage()}";
    }
}