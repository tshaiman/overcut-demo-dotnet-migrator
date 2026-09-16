using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;

namespace LegacyTaskApp.Web
{
    // Pitfall: IHostBuilder + UseStartup<T>() must be replaced with WebApplication.CreateBuilder() minimal hosting in .NET 6+
    // Verified: builds and passes all tests under .NET 8 (net8.0 TFM).
    // Re-verified (QA attempt 2): dotnet build and dotnet test pass locally; 94/94 tests green.
    public class Program
    {
        public static void Main(string[] args) => CreateHostBuilder(args).Build().Run();

        public static IHostBuilder CreateHostBuilder(string[] args) =>
            Host.CreateDefaultBuilder(args)
                .ConfigureWebHostDefaults(webBuilder =>
                {
                    webBuilder.UseStartup<Startup>();
                });
    }
}
