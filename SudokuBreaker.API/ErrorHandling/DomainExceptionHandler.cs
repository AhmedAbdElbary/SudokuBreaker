using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SudokuBreaker.Domain.Exceptions;

namespace SudokuBreaker.API.ErrorHandling
{
    /// <summary>
    /// Turns domain rule violations (invalid board, conflicting marks, ...) into 400 ProblemDetails responses.
    /// </summary>
    public sealed class DomainExceptionHandler : IExceptionHandler
    {
        private readonly IProblemDetailsService _problemDetailsService;

        public DomainExceptionHandler(IProblemDetailsService problemDetailsService)
        {
            _problemDetailsService = problemDetailsService;
        }

        public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            if (exception is not DomainException domainException)
            {
                return false;
            }

            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "The puzzle is invalid.",
                Detail = domainException.Message,
                Type = domainException.GetType().Name
            };

            if (domainException is InvalidPlacedMarksException marksException)
            {
                problem.Extensions["conflictingCells"] = marksException.ConflictingCells
                    .Select(c => new { c.Row, c.Column })
                    .ToArray();
            }

            httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
            return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = problem,
                Exception = exception
            });
        }
    }
}
