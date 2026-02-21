using Core.CrossCuttingConcerns.Serilog;
using MediatR;

namespace Core.Application.Pipelines.ExceptionHandling;

public class ExceptionHandlingBehavior<TRequest, TResponse>(LoggerServiceBase loggerServiceBase) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>, IExceptionalRequest
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        TResponse response;

        try
        {
            response = await next();
        }
        catch (Exception ex)
        {
            loggerServiceBase.Error($"An error occurred while executing the method. Method: {next.Method.Name}, Message: {ex.Message}");
            throw;
        }

        return response;
    }
}