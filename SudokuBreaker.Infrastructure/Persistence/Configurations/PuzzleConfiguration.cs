using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Infrastructure.Persistence.Configurations
{
    internal sealed class PuzzleConfiguration : IEntityTypeConfiguration<Puzzle>
    {
        public void Configure(EntityTypeBuilder<Puzzle> builder)
        {
            builder.ToTable("Puzzles");
            builder.HasKey(p => p.Id);
            builder.Property(p => p.Id).ValueGeneratedNever();

            builder.Property(p => p.Fingerprint)
                .HasConversion(f => f.Value, value => BoardFingerprint.FromString(value))
                .HasMaxLength(BoardFingerprint.Length)
                .IsFixedLength()
                .IsRequired();
            builder.HasIndex(p => p.Fingerprint).IsUnique();

            builder.Property(p => p.Algorithm)
                .HasConversion(a => a.Value, value => SolverAlgorithm.From(value))
                .HasMaxLength(SolverAlgorithm.MaxLength)
                .IsRequired();

            builder.Property(p => p.Board)
                .HasConversion(board => PuzzleJson.FromBoard(board), json => PuzzleJson.ToBoard(json))
                .HasColumnName("BoardJson")
                .IsRequired();

            builder.Property(p => p.Marks)
                .HasConversion(marks => PuzzleJson.FromMarks(marks), json => PuzzleJson.ToMarks(json))
                .HasColumnName("MarksJson")
                .IsRequired();

            builder.Property(p => p.Solution)
                .HasConversion(solution => PuzzleJson.FromSolution(solution!), json => PuzzleJson.ToSolution(json))
                .HasColumnName("SolutionJson");

            builder.Property(p => p.Status)
                .HasConversion<string>()
                .HasMaxLength(16)
                .IsRequired();

            // SQLite cannot order by DateTimeOffset, so store sortable binary values.
            builder.Property(p => p.CreatedAt).HasConversion(new DateTimeOffsetToBinaryConverter());
            builder.HasIndex(p => p.CreatedAt);
            builder.Property(p => p.SolvedAt).HasConversion(new DateTimeOffsetToBinaryConverter());

            builder.Property(p => p.SolveDuration).HasConversion(new TimeSpanToTicksConverter());
        }
    }
}
