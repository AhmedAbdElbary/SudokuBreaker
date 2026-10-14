using SudokuBreaker.Domain.Exceptions;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Services;

namespace SudokuBreaker.Application.Solvers
{
    /// <summary>
    /// Registered solvers filtered by <see cref="SolverOptions"/>. Resolves the solver a request asks for.
    /// </summary>
    public sealed class SolverCatalog
    {
        private readonly Dictionary<SolverAlgorithm, IMeowBreakerSolver> _enabled;
        private readonly Dictionary<SolverAlgorithm, IMeowBreakerSolver> _registered;

        /// <exception cref="InvalidOperationException">The configuration names unknown, duplicate or no algorithms.</exception>
        public SolverCatalog(IEnumerable<IMeowBreakerSolver> solvers, SolverOptions options)
        {
            ArgumentNullException.ThrowIfNull(solvers);
            ArgumentNullException.ThrowIfNull(options);

            var registered = new Dictionary<SolverAlgorithm, IMeowBreakerSolver>();
            foreach (var solver in solvers)
            {
                if (!registered.TryAdd(solver.Algorithm, solver))
                {
                    throw new InvalidOperationException($"Solver algorithm '{solver.Algorithm}' is registered more than once.");
                }
            }

            var enabledIds = options.Enabled.Count == 0
                ? registered.Keys.ToList()
                : options.Enabled.Select(id => ToRegisteredAlgorithm(id, registered)).Distinct().ToList();

            if (enabledIds.Count == 0)
            {
                throw new InvalidOperationException("At least one solver algorithm must be enabled.");
            }

            _enabled = enabledIds.ToDictionary(id => id, id => registered[id]);
            _registered = registered;
            Enabled = enabledIds.Select(id => registered[id]).ToArray();

            Default = string.IsNullOrWhiteSpace(options.Default)
                ? Enabled[0]
                : _enabled.GetValueOrDefault(ToRegisteredAlgorithm(options.Default, registered))
                    ?? throw new InvalidOperationException(
                        $"The default solver algorithm '{options.Default}' is not in the enabled list.");
        }

        /// <summary>
        /// Solver used when a request does not name an algorithm.
        /// </summary>
        public IMeowBreakerSolver Default { get; }

        /// <summary>
        /// Solvers clients may choose from, in configuration order.
        /// </summary>
        public IReadOnlyList<IMeowBreakerSolver> Enabled { get; }

        /// <summary>
        /// Returns the solver for <paramref name="algorithm"/>, or the default one when it is null or empty.
        /// </summary>
        /// <exception cref="UnsupportedSolverAlgorithmException">The algorithm is unknown or not enabled.</exception>
        public IMeowBreakerSolver Resolve(string? algorithm)
        {
            if (string.IsNullOrWhiteSpace(algorithm))
            {
                return Default;
            }

            if (TryParse(algorithm, out var id) && _enabled.TryGetValue(id, out var solver))
            {
                return solver;
            }

            throw new UnsupportedSolverAlgorithmException(
                $"Solver algorithm '{algorithm}' is not available. Choose one of: {string.Join(", ", _enabled.Keys)}.");
        }

        /// <summary>
        /// Returns the registered solver for <paramref name="algorithm"/> when it can record its steps,
        /// even if it is no longer enabled, so stored puzzles can still be replayed.
        /// </summary>
        /// <exception cref="UnsupportedSolverAlgorithmException">The algorithm is not registered or cannot record its steps.</exception>
        public ITraceableMeowBreakerSolver ResolveTraceable(SolverAlgorithm algorithm)
        {
            if (_registered.TryGetValue(algorithm, out var solver) && solver is ITraceableMeowBreakerSolver traceable)
            {
                return traceable;
            }

            throw new UnsupportedSolverAlgorithmException(
                $"Solver algorithm '{algorithm}' cannot replay its steps.");
        }

        private static SolverAlgorithm ToRegisteredAlgorithm(string id, Dictionary<SolverAlgorithm, IMeowBreakerSolver> registered)
        {
            if (TryParse(id, out var algorithm) && registered.ContainsKey(algorithm))
            {
                return algorithm;
            }

            throw new InvalidOperationException(
                $"Configured solver algorithm '{id}' is not registered. Registered: {string.Join(", ", registered.Keys)}.");
        }

        private static bool TryParse(string value, out SolverAlgorithm algorithm) =>
            SolverAlgorithm.TryFrom(value.Trim(), out algorithm);
    }
}
