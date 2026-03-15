using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Events;
using WSCBS_Assignment1.Data;
using WSCBS_Assignment1.Services;

var builder = WebApplication.CreateBuilder(args);

#region Logging Configuration with Serilog
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
    .MinimumLevel.Override("Serilog.AspNetCore.RequestLoggingMiddleware", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate:
        "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext:l}: {Message:lj} {Properties:j}{NewLine}{Exception}")
    .CreateLogger();

builder.Host.UseSerilog();
#endregion

builder.Services.AddControllers();

#region Authorization using Authentication Service
builder.Services.AddHttpClient("AuthService", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["AuthService:BaseUrl"]!);
    client.Timeout = TimeSpan.FromSeconds(10);
});

builder.Services.AddAuthentication("RemoteToken")
    .AddScheme<AuthenticationSchemeOptions, RemoteTokenAuthService>("RemoteToken", _ => { });

builder.Services.AddAuthorization();
#endregion

#region Database Configuration (PostgreSQL from Kubernetes environment variables)
builder.Services.AddDbContext<AppDbContext>(options =>
{
    var host = builder.Configuration["DB_HOST"];
    var port = builder.Configuration["DB_PORT"];
    var db = builder.Configuration["DB_NAME"];
    var user = builder.Configuration["DB_USER"];
    var pass = builder.Configuration["DB_PASSWORD"];

    var connectionString =
        $"Host={host};Port={port};Database={db};Username={user};Password={pass}";

    options.UseNpgsql(connectionString);
});
#endregion

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((doc, ctx, ct) =>
    {
        doc.Servers = [new() { Url = "http://localhost/us" }];
        return Task.CompletedTask;
    });
});

var app = builder.Build();

app.UsePathBase("/us");

app.UseSerilogRequestLogging(options =>
{
    options.MessageTemplate =
        "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";

    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("ClientIP", httpContext.Connection.RemoteIpAddress?.ToString());
        diagnosticContext.Set("UserAgent", httpContext.Request.Headers.UserAgent.ToString());
        diagnosticContext.Set("RequestHost", httpContext.Request.Host.Value);
    };
});

app.MapOpenApi();
app.MapScalarApiReference();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Apply database migrations automatically
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

app.Run();