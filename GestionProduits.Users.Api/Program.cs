using GestionProduits.Users.Api.Extensions;
using GestionProduits.Users.Api.Middleware;
using Microsoft.OpenApi;
using Serilog;
using Serilog.Sinks.Elasticsearch;

var elasticUri = Environment.GetEnvironmentVariable("ConnectionStrings__Elasticsearch")
              ?? "http://localhost:9200";

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console()
    .WriteTo.File("logs/users-.txt", rollingInterval: RollingInterval.Day)
    .WriteTo.Elasticsearch(new ElasticsearchSinkOptions(new Uri(elasticUri))
    {
        IndexFormat          = "gestionproduits-users-logs-{0:yyyy.MM.dd}",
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
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Users API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization", Type = SecuritySchemeType.Http,
        Scheme = "Bearer", In = ParameterLocation.Header
    });
    c.AddSecurityRequirement(_ => new OpenApiSecurityRequirement
    {
        { new OpenApiSecuritySchemeReference("Bearer"), new List<string>() }
    });
});

builder.Services.AddApplicationServices(builder.Configuration);
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddCorsPolicy();

var app = builder.Build();

// Pas de Migrate() — la table users est créée par Auth.Api au démarrage

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "Users API v1"));
}

app.MapGet("/health", () => Results.Ok("healthy"));
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseCors("AllowAngular");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
