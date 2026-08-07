using System.Text;
using FluentValidation;
using GestionProduits.Produits.Api.Data;
using GestionProduits.Produits.Api.Mappings;
using GestionProduits.Produits.Api.Repositories.Implementations;
using GestionProduits.Produits.Api.Repositories.Interfaces;
using GestionProduits.Produits.Api.Services.Implementations;
using GestionProduits.Produits.Api.Services.Interfaces;
using GestionProduits.Produits.Api.Validators;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Minio;

namespace GestionProduits.Produits.Api.Extensions;

public static class ServiceExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        var conn = configuration.GetConnectionString("DefaultConnection");
        services.AddDbContext<ProduitsDbContext>(options =>
            options.UseNpgsql(conn, npgsql =>
                npgsql.MigrationsHistoryTable("__produits_migrations")
                      .MigrationsAssembly("GestionProduits.Produits.Api")));

        var redisConn = configuration.GetConnectionString("Redis") ?? "localhost:6379";
        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = $"{redisConn},connectTimeout=500,syncTimeout=500,abortConnect=false";
            options.InstanceName  = "gestionproduits:";
        });

        services.AddScoped<IProduitRepository, ProduitRepository>();
        services.AddScoped<IProduitService, ProduitService>();
        services.AddSingleton<ICacheService, CacheService>();
        services.AddAutoMapper(typeof(MappingProfile));
        services.AddValidatorsFromAssemblyContaining<CreateProduitDtoValidator>();

        var minioEndpoint  = configuration["MinIO:Endpoint"]   ?? "localhost:9000";
        var minioAccessKey = configuration["MinIO:AccessKey"]  ?? "minioadmin";
        var minioSecretKey = configuration["MinIO:SecretKey"]  ?? "minioadmin123";
        var minioUseSsl    = bool.Parse(configuration["MinIO:UseSSL"] ?? "false");

        services.AddSingleton<IMinioClient>(new MinioClient()
            .WithEndpoint(minioEndpoint)
            .WithCredentials(minioAccessKey, minioSecretKey)
            .WithSSL(minioUseSsl)
            .Build());
        services.AddScoped<IImageService, ImageService>();

        return services;
    }

    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var key = Encoding.UTF8.GetBytes(configuration["Jwt:Key"]!);

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme    = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey        = new SymmetricSecurityKey(key),
                ValidateIssuer          = true,
                ValidIssuer             = configuration["Jwt:Issuer"],
                ValidateAudience        = true,
                ValidAudience           = configuration["Jwt:Audience"],
                ValidateLifetime        = true,
                ClockSkew               = TimeSpan.Zero
            };
        });

        services.AddAuthorization();
        return services;
    }

    public static IServiceCollection AddCorsPolicy(this IServiceCollection services)
    {
        services.AddCors(options =>
        {
            options.AddPolicy("AllowAngular", policy =>
                policy.WithOrigins("http://localhost:4200")
                      .AllowAnyHeader()
                      .AllowAnyMethod());
        });
        return services;
    }
}
