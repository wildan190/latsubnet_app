using System.Net;
using System.Text;
using FluentValidation;
using LatsubnetBackend.Application.Common.Behaviors;
using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Infrastructure.Persistence;
using LatsubnetBackend.Infrastructure.Services;
using LatsubnetBackend.Middleware;
using Mapster;
using MapsterMapper;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Kestrel hardening (mitigasi HTTP Request Smuggling / DoS seperti CVE-2025-55315)
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.AllowSynchronousIO = false;
    options.Limits.MaxRequestBodySize = 1 * 1024 * 1024; // 1 MB
    options.Limits.MaxRequestHeadersTotalSize = 16 * 1024; // 16 KB
    options.Limits.MaxRequestHeaderCount = 50;
    options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(15);
    options.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(60);
});

// Controllers & OpenAPI + Scalar
builder.Services.AddControllers();
builder.Services.AddOpenApi();

// CORS for Nuxt Frontend (mendukung multiple origin dipisah koma di App:FrontendUrl)
var rawFrontendUrls = builder.Configuration["App:FrontendUrl"] ?? "http://localhost:3000";
var allowedOrigins = rawFrontendUrls
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    .Concat(["https://app.latsubnet.com", "https://latsubnet.com", "http://localhost:3000", "http://127.0.0.1:3000"])
    .Select(u => u.TrimEnd('/'))
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();

builder.Services.AddCors(options =>
{
    options.AddPolicy("NuxtFrontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// MySQL EF Core ORM
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Server=localhost;Port=3306;Database=latsubnet_ppob;User=latsubnet;Password=latsubnet_pass;";
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 4, 0))));

// Redis Distributed Cache
var redisConnection = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = redisConnection;
    options.InstanceName = "LatsubnetPPOB:";
});

// MediatR (CQRS) + FluentValidation Pipeline
builder.Services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly));
builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly);
builder.Services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

// Mapster (Entity <-> DTO)
var mapsterConfig = TypeAdapterConfig.GlobalSettings;
mapsterConfig.Scan(typeof(Program).Assembly);
builder.Services.AddSingleton(mapsterConfig);
builder.Services.AddScoped<IMapper, ServiceMapper>();

// JWT Authentication
var jwtKey = builder.Configuration["Jwt:Key"] ?? "SuperSecretLatsubnetJwtSigningKey_ChangeInProduction_AtLeast32Chars!";
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "LatsubnetPPOB";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "LatsubnetPPOBUsers";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });
builder.Services.AddAuthorization();

// Application & Gateway Services
// Hindari Brotli auto-decompression untuk mitigasi celah dekompresi Brotli (CVE-2026-111497)
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IRedisCacheService, RedisCacheService>();
builder.Services.AddHttpClient<IDigiflazzService, DigiflazzService>()
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
    });
builder.Services.AddHttpClient<IMidtransService, MidtransService>()
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
    });

var app = builder.Build();

// Hormati X-Forwarded-Proto & X-Forwarded-For saat berada di balik reverse proxy (Nginx/Cloudflare/Traefik)
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});

app.UseMiddleware<GlobalExceptionMiddleware>();

// Security headers (defense-in-depth)
app.Use(async (context, next) =>
{
    context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
    context.Response.Headers.TryAdd("X-Frame-Options", "DENY");
    context.Response.Headers.TryAdd("Referrer-Policy", "no-referrer");
    await next();
});

// Enable OpenAPI + Scalar API Reference
app.MapOpenApi();
app.MapScalarApiReference(options =>
{
    options.Title = "Latsubnet PPOB API";
    options.Theme = ScalarTheme.DeepSpace;
});

app.UseCors("NuxtFrontend");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Auto-apply migrations & seed initial data when MySQL is reachable
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var digiflazzService = scope.ServiceProvider.GetRequiredService<IDigiflazzService>();
        await db.Database.MigrateAsync();
        await DbSeeder.SeedAsync(db, digiflazzService, logger);
        logger.LogInformation("Database migrated and seeded successfully.");
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Could not connect to MySQL on startup. Run `docker compose up -d` and restart.");
    }
}

app.Run();
