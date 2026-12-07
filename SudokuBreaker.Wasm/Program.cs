using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using SudokuBreaker.Application;
using SudokuBreaker.Application.Screenshots;
using SudokuBreaker.Infrastructure.ImageProcessing;
using SudokuBreaker.Wasm;
using SudokuBreaker.Wasm.Services;
using SudokuBreaker.Web.Api;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddApplication();
builder.Services.AddSingleton<IGridImageRecognizer, ImageSharpGridRecognizer>();
builder.Services.AddScoped<IPuzzleStore, LocalStoragePuzzleStore>();
builder.Services.AddScoped<IPuzzleClient, BrowserPuzzleClient>();

await builder.Build().RunAsync();
