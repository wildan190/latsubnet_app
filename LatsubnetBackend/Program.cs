using System.Net;
using System.Text;
using System.Threading.RateLimiting;
using FluentValidation;
using LatsubnetBackend.Application.Common.Behaviors;
using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Infrastructure.Persistence;
using LatsubnetBackend.Infrastructure.Security;
using LatsubnetBackend.Infrastructure.Services;
using LatsubnetBackend.Middleware;
using Mapster;
using MapsterMapper;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using StackExchange.Redis;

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
var publicBaseForDocs = (builder.Configuration["App:PublicBaseUrl"] ?? "https://api-latsubnet.phoenixtech.web.id").TrimEnd('/');

builder.Services.AddOpenApi(options =>
{
    // Dokumen v1 = API konsumen/internal + Open API v1.
    // Endpoint Partner v2 (/api/v2/open/*) dipisah ke dokumen "v2" agar tidak tercampur.
    options.ShouldInclude = api =>
        !(api.RelativePath is not null &&
          api.RelativePath.StartsWith("api/v2/open", StringComparison.OrdinalIgnoreCase));

    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "Latsubnet API v1 — Konsumen, Admin & Partner";
        document.Info.Version = "v1";
        document.Servers =
        [
            new Microsoft.OpenApi.OpenApiServer { Url = publicBaseForDocs }
        ];
        document.Info.Description = $$"""
            REST API Marketplace PPOB (Pulsa, Paket Data, Token PLN, Top-Up Game, dan Tagihan Pascabayar) dengan arsitektur CQRS (MediatR + FluentValidation + Mapster + MySQL + Redis).

            ### Alur Transaksi (Wallet + DB Transaction)
            1. **Auth (`POST /api/auth/otp/send` / `POST /api/auth/otp/verify`)**: Verifikasi nomor WhatsApp dan dapatkan JWT Bearer token.
            2. **Top-Up Saldo (`POST /api/wallet/topup`)**: Buyer membuat tagihan top-up saldo via Midtrans Snap (`TOPUP-...`).
            3. **Settlement Top-Up (`POST /api/webhooks/midtrans`)**: Webhook Midtrans memverifikasi SHA-512 signature lalu mengkredit `User.Balance` secara atomik di dalam `BeginTransactionAsync`.
            4. **Pembelian Produk (`POST /api/orders`)**: Wajib login (`Bearer`). Saldo user dipotong atomik di dalam `BeginTransactionAsync` (`Balance >= Amount`), stok dicek, lalu transaksi diteruskan ke Digiflazz (`max_price` = harga jual, dan `BasePrice` dicatat sesuai harga aktual Digiflazz).
            5. **Auto-Refund ke Saldo**: Jika eksekusi Digiflazz gagal (saat order, webhook `/payload` / `/api/webhooks/digiflazz`, atau `POST /api/orders/{orderCode}/check-status`), dana otomatis dikembalikan ke `User.Balance` di dalam DB Transaction sehingga dapat dipakai kembali.

            ### Embedded Payment Notification & Webhook URLs
            - **Midtrans Payment Notification URL:** `{{publicBaseForDocs}}/api/webhooks/midtrans`
            - **Digiflazz Webhook URL:** `{{publicBaseForDocs}}/api/webhooks/digiflazz` *(atau `{{publicBaseForDocs}}/payload`)*

            ### Open API v1 (Untuk Integrasi Partner / Reseller)
            1. Generate API Key melalui `POST /api/apikeys` (login JWT) → simpan key `lsub_live_...`.
            2. Kirim header `X-Api-Key: lsub_live_...` ke endpoint `/api/v1/open/*` (`GET /balance`, `GET /products`, `POST /inquiry-pln`, `POST /inquiry-postpaid`, `POST /orders`, `GET /orders/{orderCode}`, `POST /orders/{orderCode}/check-status`).

            Dokumentasi API partner v2 ada di halaman terpisah: [Partner Open API v2](/scalar/v2).
            """;

        document.Components ??= new Microsoft.OpenApi.OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, Microsoft.OpenApi.IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new Microsoft.OpenApi.OpenApiSecurityScheme
        {
            Type = Microsoft.OpenApi.SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Masukkan JWT token dari endpoint /api/auth/otp/verify"
        };
        document.Components.SecuritySchemes["ApiKey"] = new Microsoft.OpenApi.OpenApiSecurityScheme
        {
            Type = Microsoft.OpenApi.SecuritySchemeType.ApiKey,
            In = Microsoft.OpenApi.ParameterLocation.Header,
            Name = ApiKeyAuthenticationHandler.HeaderName,
            Description = "Masukkan API Key dari endpoint /api/apikeys untuk mengakses /api/v1/open/* dan /api/v2/open/*"
        };

        return Task.CompletedTask;
    });
});

// Dokumen OpenAPI terpisah khusus Partner (v2) — HANYA endpoint /api/v2/open/*,
// supaya partner tidak bingung dengan endpoint konsumen/internal.
builder.Services.AddOpenApi("v2", options =>
{
    options.ShouldInclude = api =>
        api.RelativePath is not null &&
        api.RelativePath.StartsWith("api/v2/open", StringComparison.OrdinalIgnoreCase);

    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "Latsubnet Partner API";
        document.Info.Version = "v2";
        document.Servers =
        [
            new Microsoft.OpenApi.OpenApiServer { Url = publicBaseForDocs }
        ];
        document.Info.Description = $$"""
            Partner Open API v2 — untuk aplikasi client/partner yang punya user & saldo sendiri.
            Partner **tidak ditagih** oleh Latsubnet: produk dilempar dengan harga jual asli, dan setiap request tercatat sebagai "transaksi API".
            Dokumentasi ini hanya untuk partner. Halaman konsumen dan internal ada di [API v1](/scalar/v1).

            ### Autentikasi
            Kirim header `X-Api-Key: lsub_live_...` pada setiap request. Buat API Key via `POST /api/apikeys` (login JWT) atau melalui manajemen partner admin.

            ### Endpoint
            - `GET /api/v2/open/balance` — saldo partner.
            - `GET /api/v2/open/products` — katalog produk (paging + filter).
            - `POST /api/v2/open/inquiry-pln` — cek ID pelanggan PLN.
            - `POST /api/v2/open/inquiry-postpaid` — cek tagihan pascabayar.
            - `POST /api/v2/open/orders` — buat order; kirim `refId` (idempotency) dan `testing: true` untuk sandbox.
            - `GET /api/v2/open/orders/{refId}` — cari order via `refId` partner atau `orderCode` internal.
            - `POST /api/v2/open/orders/{orderCode}/check-status` — cek status ke Digiflazz.
            - `GET /api/v2/open/sandbox/test-cases` — petunjuk uji coba sandbox.

            ### Mode Sandbox (Testing)
            Kirim `testing: true` pada `POST /orders` — transaksi **tidak** diteruskan ke Digiflazz.
            Status ditentukan digit terakhir `customerNo`: **2 = Gagal**, **3 = Pending**, digit lain = **Sukses**.
            Alur idempotency, stok, log, dan webhook tetap berjalan penuh sehingga integrasi bisa diuji end-to-end.

            ### Webhook Callback
            Saat status order final (**Success/Failed**), kami mengirim `POST` ke `CallbackUrl` partner dengan header:
            - `X-Callback-Signature: sha256=<hmac>` — HMAC-SHA256 atas body mentah memakai `CallbackSecret` partner.
            - `X-Callback-Event` dan `X-Callback-OrderCode`.
            Atur `CallbackUrl` lewat `PUT /api/partners/{userId}/webhook`.
            """;

        document.Components ??= new Microsoft.OpenApi.OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, Microsoft.OpenApi.IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["ApiKey"] = new Microsoft.OpenApi.OpenApiSecurityScheme
        {
            Type = Microsoft.OpenApi.SecuritySchemeType.ApiKey,
            In = Microsoft.OpenApi.ParameterLocation.Header,
            Name = ApiKeyAuthenticationHandler.HeaderName,
            Description = "Masukkan API Key partner (`lsub_live_...`) untuk mengakses /api/v2/open/*"
        };

        return Task.CompletedTask;
    });
});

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
// AddDbContextPool: pakai ulang instance DbContext antar-request sehingga alokasi
// & tekanan GC turun (baseline memori lebih ringan saat idle maupun saat ramai).
builder.Services.AddDbContextPool<AppDbContext>(options =>
    options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 4, 0))),
    poolSize: 32);

// Redis Distributed Cache
var redisConnection = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
var redisOptions = ConfigurationOptions.Parse(redisConnection);
// Jangan bikin app gagal start bila Redis sempat down; batasi timeout agar
// tidak menggantung, dan heartbeat ringan untuk menjaga koneksi tetap sehat.
redisOptions.AbortOnConnectFail = false;
redisOptions.ConnectTimeout = 5000;
redisOptions.ConnectRetry = 2;
redisOptions.KeepAlive = 30;
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.ConfigurationOptions = redisOptions;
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
    })
    .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(
        ApiKeyAuthenticationHandler.SchemeName, _ => { });
builder.Services.AddAuthorization();

// Rate Limiting (proteksi brute-force Auth, spam Inquiry Digiflazz, dan Open API)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("Auth", o =>
    {
        o.PermitLimit = 15;
        o.Window = TimeSpan.FromMinutes(1);
        o.QueueLimit = 0;
    });
    options.AddFixedWindowLimiter("OtpSend", o =>
    {
        o.PermitLimit = 3;
        o.Window = TimeSpan.FromMinutes(10);
        o.QueueLimit = 0;
    });
    options.AddFixedWindowLimiter("OtpVerify", o =>
    {
        o.PermitLimit = 10;
        o.Window = TimeSpan.FromMinutes(1);
        o.QueueLimit = 0;
    });
    options.AddFixedWindowLimiter("Inquiry", o =>
    {
        o.PermitLimit = 30;
        o.Window = TimeSpan.FromMinutes(1);
        o.QueueLimit = 0;
    });
    options.AddFixedWindowLimiter("OpenApi", o =>
    {
        o.PermitLimit = 60;
        o.Window = TimeSpan.FromMinutes(1);
        o.QueueLimit = 0;
    });
});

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
builder.Services.AddHttpClient<IWhatsAppOtpSender, FazzpassWhatsAppOtpSender>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
});
// Webhook callback ke partner (timeout pendek agar tidak menahan request order terlalu lama).
builder.Services.AddHttpClient<IPartnerWebhookService, PartnerWebhookService>()
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
    })
    .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(10));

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
    options.Title = "Latsubnet PPOB API — Pilih Dokumentasi";
    options.Theme = ScalarTheme.DeepSpace;
    options.AddDocument("v1", "API v1 — Konsumen, Admin & Partner", "/openapi/v1.json", isDefault: true);
    options.AddDocument("v2", "Partner API v2 — Integrasi Reseller", "/openapi/v2.json");
});

app.UseCors("NuxtFrontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
// Audit "transaksi API" partner (harus setelah autentikasi agar identitas partner terbaca).
app.UseMiddleware<ApiRequestLogMiddleware>();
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
        await DbSeeder.SeedAsync(
            db,
            digiflazzService,
            logger,
            builder.Configuration["SeedAdmin:PhoneNumber"],
            builder.Configuration["SeedAdmin:Password"]);
        logger.LogInformation("Database migrated and seeded successfully.");
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Could not connect to MySQL on startup. Run `docker compose up -d` and restart.");
    }
}

app.Run();
