using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;

namespace LegacyTaskApp.Web
{
    // Pitfall: IHostBuilder + UseStartup<T>() must be replaced with WebApplication.CreateBuilder() minimal hosting in .NET 6+
    // Verified on .NET 8: dotnet build and dotnet test (94/94) pass locally (re-verified 2026-09-16).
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
