namespace SudokuBreaker.Application.Solvers
{
    /// <summary>
    /// Which solver algorithms the application offers. Bound from the "Solvers" configuration section.
    /// </summary>
    public sealed class SolverOptions
    {
        public const string SectionName = "Solvers";

        /// <summary>
        /// Algorithm used when a request does not name one. Defaults to the first enabled algorithm.
        /// </summary>
        public string? Default { get; set; }

        /// <summary>
        /// Algorithm ids clients may choose from. Empty means every registered algorithm.
        /// </summary>
        public IList<string> Enabled { get; set; } = new List<string>();
    }
}
