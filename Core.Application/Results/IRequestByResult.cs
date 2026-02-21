using MediatR;

namespace Core.Application.Results;

/// <summary>
/// MediatR request interface that returns a Result
/// </summary>
public interface IRequestByResult : IRequest<Result>
{
}

/// <summary>
/// MediatR request interface that returns a <see cref="Result{T}"/>
/// </summary>
public interface IRequestByResult<T> : IRequest<Result<T>>
{
}







