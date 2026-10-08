using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SudokuBreaker.Application.Abstractions;
using SudokuBreaker.Application.Screenshots;
using SudokuBreaker.Domain.Repositories;
using SudokuBreaker.Infrastructure.ImageProcessing;
using SudokuBreaker.Infrastructure.Persistence;
using SudokuBreaker.Infrastructure.Tracing;

namespace SudokuBreaker.Infrastructure
{
	public static class DependencyInjection
	{
		public const string ConnectionStringName = "SudokuBreaker";

		public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
		{
			var connectionString = configuration.GetConnectionString(ConnectionStringName)
				?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");

			services.AddDbContext<SudokuBreakerDbContext>(options => options.UseSqlite(connectionString));
			services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<SudokuBreakerDbContext>());
			services.AddScoped<IPuzzleRepository, PuzzleRepository>();
			services.AddScoped<ISolverTraceRepository, SolverTraceRepository>();
			services.AddSingleton<ChannelTraceWriteQueue>();
			services.AddSingleton<ITraceWriteQueue>(sp => sp.GetRequiredService<ChannelTraceWriteQueue>());
			services.AddHostedService<TraceWriterService>();
			services.AddSingleton<IGridImageRecognizer, ImageSharpGridRecognizer>();

			return services;
		}

		/// <summary>
		/// Creates or upgrades the SQLite database to the latest migration.
		/// </summary>
		public static async Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
		{
			await using var scope = services.CreateAsyncScope();
			var dbContext = scope.ServiceProvider.GetRequiredService<SudokuBreakerDbContext>();
			await dbContext.Database.MigrateAsync(cancellationToken);
		}
	}
}
