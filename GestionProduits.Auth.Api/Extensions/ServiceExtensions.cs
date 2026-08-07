using GestionProduits.Auth.Api.Data;
using GestionProduits.Auth.Api.Services.Implementations;
using GestionProduits.Auth.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace GestionProduits.Auth.Api.Extensions;

public static class ServiceExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        // AuthDbContext conservé uniquement pour la migration CreateUsers (crée public.users)
        var conn = configuration.GetConnectionString("DefaultConnection");
        services.AddDbContext<AuthDbContext>(options =>
            options.UseNpgsql(conn, npgsql =>
                npgsql.MigrationsHistoryTable("__auth_migrations")
                      .MigrationsAssembly("GestionProduits.Auth.Api")));

        services.AddScoped<IKeycloakService, KeycloakService>();

        services.AddHttpClient("users-api", c =>
            c.BaseAddress = new Uri(configuration["Services:UsersApi"] ?? "http://localhost:5030"));

        services.AddHttpClient("keycloak");

        return services;
    }

    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var authority = configuration["Keycloak:Authority"]!;

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme    = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.Authority            = authority;
            options.RequireHttpsMetadata = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateAudience = false,
                ValidateLifetime = true,
                ClockSkew        = TimeSpan.Zero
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
