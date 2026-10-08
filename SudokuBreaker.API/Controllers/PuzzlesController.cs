using Microsoft.AspNetCore.Mvc;
using SudokuBreaker.Application.Puzzles.Commands;
using SudokuBreaker.Application.Puzzles.Dtos;
using SudokuBreaker.Application.Puzzles.Queries;
using SudokuBreaker.Application.Solvers;

namespace SudokuBreaker.API.Controllers
{
    [ApiController]
    [Route("api/puzzles")]
    public class PuzzlesController : ControllerBase
    {
        /// <summary>
        /// Solves a board. Returns 200 with the cats, or 422 with the stored puzzle when no solution exists.
        /// </summary>
        [HttpPost("solve")]
        [ProducesResponseType<PuzzleDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<PuzzleDto>(StatusCodes.Status422UnprocessableEntity)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<PuzzleDto>> Solve(
            [FromBody] SolvePuzzleCommand command,
            [FromServices] SolvePuzzleHandler handler,
            CancellationToken cancellationToken)
        {
            var puzzle = await handler.HandleAsync(command, cancellationToken);

            return puzzle.Status == "Unsolvable" ? UnprocessableEntity(puzzle) : Ok(puzzle);
        }

        [HttpGet("{id:guid}")]
        [ProducesResponseType<PuzzleDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<PuzzleDto>> GetById(
            Guid id,
            [FromServices] GetPuzzleByIdHandler handler,
            CancellationToken cancellationToken)
        {
            var puzzle = await handler.HandleAsync(new GetPuzzleByIdQuery(id), cancellationToken);

            return puzzle is null ? NotFound() : Ok(puzzle);
        }

        /// <summary>
        /// Recorded solver steps for replaying the search. Regenerated when not stored.
        /// </summary>
        [HttpGet("{id:guid}/trace")]
        [ProducesResponseType<SolverTraceDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<SolverTraceDto>> GetTrace(
            Guid id,
            [FromServices] GetPuzzleTraceHandler handler,
            CancellationToken cancellationToken)
        {
            var trace = await handler.HandleAsync(new GetPuzzleTraceQuery(id), cancellationToken);

            return trace is null ? NotFound() : Ok(trace);
        }

        /// <summary>
        /// Most recently solved puzzles first.
        /// </summary>
        [HttpGet("history")]
        [ProducesResponseType<IReadOnlyList<PuzzleDto>>(StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<PuzzleDto>>> GetHistory(
            [FromServices] GetPuzzleHistoryHandler handler,
            CancellationToken cancellationToken,
            [FromQuery] int count = GetPuzzleHistoryHandler.DefaultCount)
        {
            return Ok(await handler.HandleAsync(new GetPuzzleHistoryQuery(count), cancellationToken));
        }

        /// <summary>
        /// Solver algorithms the client may choose from, and the default one.
        /// </summary>
        [HttpGet("algorithms")]
        [ProducesResponseType<SolverAlgorithmsDto>(StatusCodes.Status200OK)]
        public ActionResult<SolverAlgorithmsDto> GetAlgorithms([FromServices] GetSolverAlgorithmsHandler handler)
        {
            return Ok(handler.Handle(new GetSolverAlgorithmsQuery()));
        }
    }
}
