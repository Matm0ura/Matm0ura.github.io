using Matmoura.Shared;
using Matmoura.Web;
using Matmoura.Web.Services;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");

builder.Services.AddSingleton(services => (IJSInProcessRuntime)services.GetRequiredService<IJSRuntime>());
builder.Services.AddSingleton<AppState>();
builder.Services.AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(90) }); // Gemini can take its time
builder.Services.AddSingleton<ReceiptReader>();

var host = builder.Build();
host.Services.GetRequiredService<AppState>().Load();
await host.RunAsync();
