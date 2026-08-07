using System.Text;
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
        var conn = configuration.GetConnectionString("DefaultConnection");
        services.AddDbContext<AuthDbContext>(options =>
            options.UseNpgsql(conn, npgsql =>
                npgsql.MigrationsHistoryTable("__auth_migrations")
                      .MigrationsAssembly("GestionProduits.Auth.Api")));

        services.AddScoped<ITokenService, TokenService>();

        var usersApiUrl = configuration["Services:UsersApi"] ?? "http://localhost:5030";
        services.AddHttpClient("users-api", c => c.BaseAddress = new Uri(usersApiUrl));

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
