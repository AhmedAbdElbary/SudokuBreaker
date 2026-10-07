using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SudokuBreaker.Application.Screenshots;

namespace SudokuBreaker.API.ErrorHandling
{
    /// <summary>
    /// Turns unreadable screenshots or screenshots without a recognizable board into 422 ProblemDetails responses.
    /// </summary>
    public sealed class ImageRecognitionExceptionHandler : IExceptionHandler
    {
        private readonly IProblemDetailsService _problemDetailsService;

        public ImageRecognitionExceptionHandler(IProblemDetailsService problemDetailsService)
        {
            _problemDetailsService = problemDetailsService;
        }

        public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            if (exception is not ImageRecognitionException)
            {
                return false;
            }

            httpContext.Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
            return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status422UnprocessableEntity,
                    Title = "The screenshot could not be analyzed.",
                    Detail = exception.Message,
                    Type = nameof(ImageRecognitionException)
                },
                Exception = exception
            });
        }
    }
}
