using Core.CrossCuttingConcerns.Logging;
using Core.CrossCuttingConcerns.Serilog;
using MediatR;
using Microsoft.AspNetCore.Http;
using System.Text.Json;

namespace Core.Application.Pipelines.Logging;

public class LoggingBehavior<TRequest, TResponse>(IHttpContextAccessor httpContextAccessor, LoggerServiceBase loggerServiceBase) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>, ILoggableRequest
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        List<LogParameter> logParameters =
            new()
            {
                new LogParameter{Type= request.GetType().Name, Value= request },
            };

        LogDetail logDetail
            = new()
            {
                MethodName = next.Method.Name,
                Parameters = logParameters,
                User = httpContextAccessor.HttpContext!.User.Identity?.Name??"?"
            };

        loggerServiceBase.Info(JsonSerializer.Serialize(logDetail));
        return await next();
    }
}
