using Microsoft.AspNetCore.Mvc;
using SudokuBreaker.Application.Screenshots;

namespace SudokuBreaker.API.Controllers
{
    [ApiController]
    [Route("api/puzzles")]
    public class ScreenshotsController : ControllerBase
    {
        public const long MaxUploadBytes = 10 * 1024 * 1024;

        private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "image/png",
            "image/jpeg",
            "image/webp",
            "image/bmp",
            "image/gif"
        };

        /// <summary>
        /// Detects the board layout and existing cats/crosses in a screenshot. The result is not stored; send the (corrected) regions to solve.
        /// Optionally pass cropX, cropY, cropWidth and cropHeight (source image pixels) to skip automatic board detection.
        /// </summary>
        [HttpPost("analyze")]
        [RequestSizeLimit(MaxUploadBytes + 64 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes + 64 * 1024)]
        [Consumes("multipart/form-data")]
        [ProducesResponseType<ScreenshotAnalysisDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
        public async Task<ActionResult<ScreenshotAnalysisDto>> Analyze(
            IFormFile? image,
            [FromForm] int? cropX,
            [FromForm] int? cropY,
            [FromForm] int? cropWidth,
            [FromForm] int? cropHeight,
            [FromServices] AnalyzeScreenshotHandler handler,
            CancellationToken cancellationToken)
        {
            if (image is null || image.Length == 0)
            {
                return Problem(
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "No screenshot was uploaded.",
                    detail: "Send the image as multipart/form-data in a field named 'image'.");
            }

            if (image.Length > MaxUploadBytes)
            {
                return Problem(
                    statusCode: StatusCodes.Status413PayloadTooLarge,
                    title: "The screenshot is too large.",
                    detail: $"The maximum size is {MaxUploadBytes / (1024 * 1024)} MB.");
            }

            if (!AllowedContentTypes.Contains(image.ContentType))
            {
                return Problem(
                    statusCode: StatusCodes.Status415UnsupportedMediaType,
                    title: "Unsupported image type.",
                    detail: $"Allowed types: {string.Join(", ", AllowedContentTypes)}.");
            }

            PixelRectangleDto? crop = null;
            var cropValues = new[] { cropX, cropY, cropWidth, cropHeight };
            if (cropValues.Any(v => v.HasValue))
            {
                if (cropValues.Any(v => !v.HasValue) || cropX < 0 || cropY < 0 || cropWidth <= 0 || cropHeight <= 0)
                {
                    return Problem(
                        statusCode: StatusCodes.Status400BadRequest,
                        title: "Invalid crop area.",
                        detail: "Send all of cropX, cropY, cropWidth and cropHeight; X and Y must not be negative and the size must be positive.");
                }

                crop = new PixelRectangleDto(cropX!.Value, cropY!.Value, cropWidth!.Value, cropHeight!.Value);
            }

            await using var stream = image.OpenReadStream();
            return Ok(await handler.HandleAsync(new AnalyzeScreenshotCommand(stream, crop), cancellationToken));
        }
    }
}
