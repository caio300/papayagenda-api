using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PapayAgenda.Infrastructure.Data;

namespace PapayAgenda.Tests.Infrastructure;

public sealed class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    private const string TestJwtKey = "PapayAgenda.Tests.SigningKey-AtLeast32Bytes!";
    private static readonly object JwtEnvironmentLock = new();
    private readonly string _databaseName = $"PapayAgendaTests-{Guid.NewGuid():N}";
    private readonly string _webRootPath = Path.Combine(
        Path.GetTempPath(),
        $"PapayAgenda.Tests-{Guid.NewGuid():N}");
    private readonly bool _trustForwardedHeaders;

    public CustomWebApplicationFactory(bool trustForwardedHeaders = false)
    {
        _trustForwardedHeaders = trustForwardedHeaders;
        Directory.CreateDirectory(_webRootPath);

        lock (JwtEnvironmentLock)
        {
            var previousKey = Environment.GetEnvironmentVariable("Jwt__Key");
            var previousIssuer = Environment.GetEnvironmentVariable("Jwt__Issuer");
            var previousAudience = Environment.GetEnvironmentVariable("Jwt__Audience");

            try
            {
                Environment.SetEnvironmentVariable("Jwt__Key", TestJwtKey);
                Environment.SetEnvironmentVariable("Jwt__Issuer", "PapayAgenda.Tests");
                Environment.SetEnvironmentVariable("Jwt__Audience", "PapayAgenda.Tests.Client");
                _ = Services;
            }
            finally
            {
                Environment.SetEnvironmentVariable("Jwt__Key", previousKey);
                Environment.SetEnvironmentVariable("Jwt__Issuer", previousIssuer);
                Environment.SetEnvironmentVariable("Jwt__Audience", previousAudience);
            }
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseWebRoot(_webRootPath);
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = TestJwtKey,
                ["Jwt:Issuer"] = "PapayAgenda.Tests",
                ["Jwt:Audience"] = "PapayAgenda.Tests.Client",
                ["Admin:Emails:0"] = "admin@papayagenda.tests"
            });
        });

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();

            services.AddDbContext<AppDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            if (_trustForwardedHeaders)
            {
                services.PostConfigure<ForwardedHeadersOptions>(options =>
                {
                    options.KnownNetworks.Clear();
                    options.KnownProxies.Clear();
                });
            }
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing && Directory.Exists(_webRootPath))
        {
            Directory.Delete(_webRootPath, recursive: true);
        }
    }
}
