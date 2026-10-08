using System.Text.Json.Serialization;
using SudokuBreaker.API.ErrorHandling;
using SudokuBreaker.Application;
using SudokuBreaker.Application.Solvers;
using SudokuBreaker.Infrastructure;

const string WebCorsPolicy = "Web";

var builder = WebApplication.CreateBuilder(args);

builder.Services
	.AddControllers()
	.AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddExceptionHandler<ImageRecognitionExceptionHandler>();

builder.Services.AddCors(options => options.AddPolicy(WebCorsPolicy, policy => policy
	.WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>())
	.AllowAnyHeader()
	.AllowAnyMethod()));

builder.Services.AddApplication(
	builder.Configuration.GetSection(SolverOptions.SectionName).Get<SolverOptions>() ?? new SolverOptions());
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

// Fail fast on a misconfigured "Solvers" section.
_ = app.Services.GetRequiredService<SolverCatalog>();

await app.Services.MigrateDatabaseAsync();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
	app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseCors(WebCorsPolicy);

app.MapControllers();

await app.RunAsync();
