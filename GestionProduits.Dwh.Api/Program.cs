using GestionProduits.Dwh.Api.Data;
using GestionProduits.Dwh.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using Serilog;
using Serilog.Sinks.Elasticsearch;

var elasticUri = Environment.GetEnvironmentVariable("ConnectionStrings__Elasticsearch")
              ?? "http://localhost:9200";

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console()
    .WriteTo.File("logs/dwh-.txt", rollingInterval: RollingInterval.Day)
    .WriteTo.Elasticsearch(new ElasticsearchSinkOptions(new Uri(elasticUri))
    {
        IndexFormat          = "gestionproduits-dwh-logs-{0:yyyy.MM.dd}",
        AutoRegisterTemplate = true,
        NumberOfShards       = 1,
        NumberOfReplicas     = 0,
        FailureCallback      = (e, ex) => Console.WriteLine($"[Serilog-ES] {ex?.Message}"),
        EmitEventFailure     = EmitEventFailureHandling.WriteToSelfLog
    })
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "DWH API", Version = "v1" }));

var connStr = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<DwhDbContext>(options =>
    options.UseNpgsql(connStr, b =>
        b.MigrationsHistoryTable("__dwh_migrations")));

builder.Services.AddScoped<RefreshService>();
builder.Services.AddHostedService<DwhRefreshBackgroundService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<DwhDbContext>();
    db.Database.Migrate();
}

app.UseExceptionHandler(errApp => errApp.Run(async ctx =>
{
    ctx.Response.StatusCode = 500;
    ctx.Response.ContentType = "application/json";
    await ctx.Response.WriteAsJsonAsync(new { message = "Erreur interne du serveur" });
}));

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "DWH API v1"));
}

app.MapGet("/health", () => Results.Ok("healthy"));
app.MapControllers();

app.Run();
