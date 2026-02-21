using Core.CrossCuttingConcerns.Exceptions.Types;
using Refit;
using System.Text.Json;
using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Core.Application.Results;

public static class ResultExtensions
{
    /// <summary>
    /// Converts an Exception to a Result
    /// </summary>
    public static Result ToResult(this Exception exception)
    {
        return exception switch
        {
            ValidationException validationException => HandleValidationException(validationException),
            BusinessException businessException => Result.Failure(
                businessException.Message ?? "Business rule violation",
                "BUSINESS_ERROR"),
            AuthorizationException authException => Result.Forbidden(
                authException.Message ?? "Access forbidden",
                "AUTHORIZATION_ERROR"),
            _ => Result.Failure(
                exception.Message ?? "An error occurred",
                "UNKNOWN_ERROR")
        };
    }

    /// <summary>
    /// Converts an Exception to a <see cref="Result{T}"/>
    /// </summary>
    public static Result<T> ToResult<T>(this Exception exception)
    {
        return exception switch
        {
            ValidationException validationException => HandleValidationException<T>(validationException),
            BusinessException businessException => Result<T>.Failure(
                businessException.Message ?? "Business rule violation",
                "BUSINESS_ERROR"),
            AuthorizationException authException => Result<T>.Forbidden(
                authException.Message ?? "Access forbidden",
                "AUTHORIZATION_ERROR"),
            _ => Result<T>.Failure(
                exception.Message ?? "An error occurred",
                "UNKNOWN_ERROR")
        };
    }

    /// <summary>
    /// Converts Refit ApiException to Result
    /// </summary>
    public static Result ErrorFromApiException(ApiException exception)
    {
        if (string.IsNullOrEmpty(exception.Content))
        {
            var problemDetails = new ProblemDetails
            {
                Title = exception.Message,
                Status = (int)exception.StatusCode
            };
            return Result.Error(problemDetails, exception.StatusCode);
        }

        try
        {
            var problemDetails = JsonSerializer.Deserialize<ProblemDetails>(
                exception.Content,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            return Result.Error(problemDetails!, exception.StatusCode);
        }
        catch
        {
            var problemDetails = new ProblemDetails
            {
                Title = exception.Message,
                Detail = exception.Content,
                Status = (int)exception.StatusCode
            };
            return Result.Error(problemDetails, exception.StatusCode);
        }
    }

    /// <summary>
    /// Converts Refit ApiException to <see cref="Result{T}"/>
    /// </summary>
    public static Result<T> ErrorFromApiException<T>(ApiException exception)
    {
        if (string.IsNullOrEmpty(exception.Content))
        {
            var problemDetails = new ProblemDetails
            {
                Title = exception.Message,
                Status = (int)exception.StatusCode
            };
            return Result<T>.Error(problemDetails, exception.StatusCode);
        }

        try
        {
            var problemDetails = JsonSerializer.Deserialize<ProblemDetails>(
                exception.Content,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            return Result<T>.Error(problemDetails!, exception.StatusCode);
        }
        catch
        {
            var problemDetails = new ProblemDetails
            {
                Title = exception.Message,
                Detail = exception.Content,
                Status = (int)exception.StatusCode
            };
            return Result<T>.Error(problemDetails, exception.StatusCode);
        }
    }

    /// <summary>
    /// Wraps a try-catch block and returns a Result
    /// </summary>
    public static Result Try(Action action)
    {
        try
        {
            action();
            return Result.Success();
        }
        catch (Exception ex)
        {
            return ex.ToResult();
        }
    }

    /// <summary>
    /// Wraps a try-catch block and returns a <see cref="Result{T}"/>
    /// </summary>
    public static Result<T> Try<T>(Func<T> func)
    {
        try
        {
            var result = func();
            return Result<T>.Success(result);
        }
        catch (Exception ex)
        {
            return ex.ToResult<T>();
        }
    }

    /// <summary>
    /// Wraps an async try-catch block and returns a Result
    /// </summary>
    public static async Task<Result> TryAsync(Func<Task> func)
    {
        try
        {
            await func();
            return Result.Success();
        }
        catch (Exception ex)
        {
            return ex.ToResult();
        }
    }

    /// <summary>
    /// Wraps an async try-catch block and returns a <see cref="Result{T}"/>
    /// </summary>
    public static async Task<Result<T>> TryAsync<T>(Func<Task<T>> func)
    {
        try
        {
            var result = await func();
            return Result<T>.Success(result);
        }
        catch (Exception ex)
        {
            return ex.ToResult<T>();
        }
    }

    /// <summary>
    /// Combines multiple results into a single result
    /// </summary>
    public static Result Combine(params Result[] results)
    {
        var failures = results.Where(r => r.IsFailure).ToList();

        if (!failures.Any())
            return Result.Success();

        var allErrors = failures.SelectMany(f => f.Errors).ToList();
        return Result.Failure(allErrors);
    }

    /// <summary>
    /// Ensures a condition is true, otherwise returns a failure result
    /// </summary>
    public static Result Ensure(this Result result, Func<bool> predicate, Error error)
    {
        if (result.IsFailure)
            return result;

        return predicate() ? result : Result.Failure(error);
    }

    /// <summary>
    /// Ensures a condition is true for <see cref="Result{T}"/>, otherwise returns a failure result
    /// </summary>
    public static Result<T> Ensure<T>(this Result<T> result, Func<T, bool> predicate, Error error)
    {
        if (result.IsFailure)
            return result;

        return predicate(result.Value) ? result : Result<T>.Failure(error);
    }

    /// <summary>
    /// Executes an action if the result is successful (for side effects)
    /// </summary>
    public static Result Tap(this Result result, Action action)
    {
        if (result.IsSuccess)
            action();

        return result;
    }

    /// <summary>
    /// Executes an action if the <see cref="Result{T}"/> is successful (for side effects)
    /// </summary>
    public static Result<T> Tap<T>(this Result<T> result, Action<T> action)
    {
        if (result.IsSuccess)
            action(result.Value);

        return result;
    }

    /// <summary>
    /// Executes an action if the result is failed (for side effects like logging)
    /// </summary>
    public static Result OnFailure(this Result result, Action<IReadOnlyList<Error>> action)
    {
        if (result.IsFailure)
            action(result.Errors);

        return result;
    }

    /// <summary>
    /// Executes an action if the <see cref="Result{T}"/> is failed (for side effects like logging)
    /// </summary>
    public static Result<T> OnFailure<T>(this Result<T> result, Action<IReadOnlyList<Error>> action)
    {
        if (result.IsFailure)
            action(result.Errors);

        return result;
    }

    #region Private Helper Methods

    private static Result HandleValidationException(ValidationException validationException)
    {
        if (validationException.Errors?.Any() == true)
        {
            var errors = validationException.Errors.Select(e =>
                Results.Error.Validation(
                    string.Join(", ", e.Errors ?? Array.Empty<string>()),
                    $"VALIDATION_{e.Property?.ToUpperInvariant()}"
                )).ToList();

            return Result.ValidationFailure(errors);
        }

        return Result.ValidationFailure(
            validationException.Message ?? "Validation error",
            "VALIDATION_ERROR");
    }

    private static Result<T> HandleValidationException<T>(ValidationException validationException)
    {
        if (validationException.Errors?.Any() == true)
        {
            var errors = validationException.Errors.Select(e =>
                Results.Error.Validation(
                    string.Join(", ", e.Errors ?? Array.Empty<string>()),
                    $"VALIDATION_{e.Property?.ToUpperInvariant()}"
                )).ToList();

            return Result<T>.ValidationFailure(errors);
        }

        return Result<T>.ValidationFailure(
            validationException.Message ?? "Validation error",
            "VALIDATION_ERROR");
    }

    #endregion
}

