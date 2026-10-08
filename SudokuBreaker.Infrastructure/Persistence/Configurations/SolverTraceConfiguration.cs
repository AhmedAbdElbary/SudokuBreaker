using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SudokuBreaker.Domain.Models;
using SudokuBreaker.Domain.Models.Tracing;

namespace SudokuBreaker.Infrastructure.Persistence.Configurations
{
    internal sealed class SolverTraceConfiguration : IEntityTypeConfiguration<SolverTrace>
    {
        public void Configure(EntityTypeBuilder<SolverTrace> builder)
        {
            builder.ToTable("PuzzleTraces");
            builder.HasKey(t => t.PuzzleId);
            builder.Property(t => t.PuzzleId).ValueGeneratedNever();

            builder.HasOne<Puzzle>()
                .WithOne()
                .HasForeignKey<SolverTrace>(t => t.PuzzleId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Property(t => t.BoardSize).IsRequired();
            builder.Property(t => t.TotalSteps).IsRequired();

            // Traces are written once and never edited, so comparing by reference is enough.
            builder.Property(t => t.Steps)
                .HasConversion(
                    steps => SolverTraceJson.FromSteps(steps),
                    json => SolverTraceJson.ToSteps(json),
                    new ValueComparer<IReadOnlyList<SolverStep>>(
                        (left, right) => ReferenceEquals(left, right),
                        steps => steps.Count,
                        steps => steps))
                .HasColumnName("StepsJson")
                .IsRequired();

            builder.Ignore(t => t.IsTruncated);
        }
    }
}
