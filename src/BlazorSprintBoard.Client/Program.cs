using BlazorSprintBoard.Client.Services;
using BlazorSprintBoard.Core.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

namespace BlazorSprintBoard.Client
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebAssemblyHostBuilder.CreateDefault(args);
            builder.RootComponents.Add<App>("#app");
            builder.RootComponents.Add<HeadOutlet>("head::after");

            builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
            builder.Services.AddSingleton<SprintBoardService>();
            builder.Services.AddScoped<LocalStorageBoardProvider>();
            builder.Services.AddSingleton<SimulatedApiBoardProvider>();
            builder.Services.AddScoped<HttpApiBoardProvider>();
            builder.Services.AddScoped<BoardStateService>();

            await builder.Build().RunAsync();
        }
    }
}
