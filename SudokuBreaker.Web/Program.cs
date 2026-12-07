using SudokuBreaker.Web.Api;
using SudokuBreaker.Web.Components;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var apiBaseUrl = builder.Configuration["Api:BaseUrl"]
    ?? throw new InvalidOperationException("Configuration value 'Api:BaseUrl' is missing.");
builder.Services.AddHttpClient<PuzzleApiClient>(client => client.BaseAddress = new Uri(apiBaseUrl));
builder.Services.AddScoped<IPuzzleClient>(sp => sp.GetRequiredService<PuzzleApiClient>());

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies(typeof(SudokuBreaker.Web.Components.Pages.Home).Assembly);

app.Run();
