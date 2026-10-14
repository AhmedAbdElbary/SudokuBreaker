using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SudokuBreaker.Application.Puzzles.Commands;
using SudokuBreaker.Application.Puzzles.Queries;
using SudokuBreaker.Application.Screenshots;
using SudokuBreaker.Application.Solvers;
using SudokuBreaker.Application.Tracing;
using SudokuBreaker.Domain.Services;
using SudokuBreaker.Domain.Services.Solvers.BacktrackingMrv;
using SudokuBreaker.Domain.Services.Solvers.RowByRow;

namespace SudokuBreaker.Application
{
    public static class DependencyInjection
    {
        /// <param name="solverOptions">Enabled and default algorithms; null enables every registered algorithm.</param>
        public static IServiceCollection AddApplication(this IServiceCollection services, SolverOptions? solverOptions = null)
        {
            services.TryAddSingleton(TimeProvider.System);

            // Register every algorithm here; configuration decides which ones clients can use.
            services.AddSingleton<IMeowBreakerSolver, BacktrackingMeowBreakerSolver>();
            services.AddSingleton<IMeowBreakerSolver, RowByRowBacktrackingSolver>();
            services.AddSingleton(solverOptions ?? new SolverOptions());
            services.AddSingleton<SolverCatalog>();
            services.AddSingleton<SolverTraceGenerator>();

            services.AddScoped<SolvePuzzleHandler>();
            services.AddScoped<GetPuzzleByIdHandler>();
            services.AddScoped<GetPuzzleHistoryHandler>();
            services.AddScoped<GetPuzzleTraceHandler>();
            services.AddScoped<AnalyzeScreenshotHandler>();
            services.AddScoped<GetSolverAlgorithmsHandler>();

            return services;
        }
    }
}
