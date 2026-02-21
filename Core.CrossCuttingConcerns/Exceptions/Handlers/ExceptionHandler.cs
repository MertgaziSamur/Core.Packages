using Core.CrossCuttingConcerns.Exceptions.Types;

namespace Core.CrossCuttingConcerns.Exceptions.Handlers;

public abstract class ExceptionHandler
{
    public Task HandleExceptionAsync(Exception exception) =>
        exception switch
        {
            BusinessException businessException => HandleException(businessException),
            ValidationException validationException => HandleException(validationException),
            FileValidationException fileValidationException => HandleException(fileValidationException),
            FileStorageException fileStorageException => HandleException(fileStorageException),
            _ => HandleException(exception)
        };

    protected abstract Task HandleException(BusinessException businessException);
    protected abstract Task HandleException(ValidationException validationException);
    protected abstract Task HandleException(FileValidationException fileValidationException);
    protected abstract Task HandleException(FileStorageException fileStorageException);
    protected abstract Task HandleException(Exception exception);

}
