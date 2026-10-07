using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SudokuBreaker.Application.Abstractions;
using SudokuBreaker.Domain.Models;

namespace SudokuBreaker.Infrastructure.Persistence
{
    public sealed class SudokuBreakerDbContext : DbContext, IUnitOfWork
    {
        private const int SqliteConstraintErrorCode = 19;

        public SudokuBreakerDbContext(DbContextOptions<SudokuBreakerDbContext> options)
            : base(options)
        {
        }

        public DbSet<Puzzle> Puzzles => Set<Puzzle>();

        async Task IUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken)
        {
            try
            {
                await SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (exception.InnerException is SqliteException { SqliteErrorCode: SqliteConstraintErrorCode })
            {
                ChangeTracker.Clear();
                throw new DuplicatePuzzleException("A puzzle with the same fingerprint already exists.", exception);
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(SudokuBreakerDbContext).Assembly);
        }
    }
}
