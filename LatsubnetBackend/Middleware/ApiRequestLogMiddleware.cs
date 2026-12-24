using System.Diagnostics;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Infrastructure.Persistence;

namespace LatsubnetBackend.Middleware;

/// <summary>
/// Mencatat setiap request ke Open API partner (/api/v1/open/* dan /api/v2/open/*) sebagai
/// "transaksi API" ke tabel api_request_logs: partner, endpoint, request/response (dipotong),
/// status, latency, dan IP. Hanya aktif untuk jalur Open API agar endpoint lain tidak terbebani.
/// </summary>
public class ApiRequestLogMiddleware(RequestDelegate next, ILogger<ApiRequestLogMiddleware> logger)
{
    private static readonly string[] OpenApiPrefixes = ["/api/v1/open", "/api/v2/open"];
    private const int MaxBodyChars = 8000;
    private const int MaxQueryChars = 500;

    public async Task InvokeAsync(HttpContext context)
    {
        if (!OpenApiPrefixes.Any(p => context.Request.Path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase)))
        {
            await next(context);
            return;
        }

        var stopwatch = Stopwatch.StartNew();
        var requestBody = await ReadRequestBodyAsync(context);

        var originalBody = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;

        try
        {
            await next(context);
        }
        finally
        {
            context.Response.Body = originalBody;
            stopwatch.Stop();

            buffer.Position = 0;
            var responseBody = await ReadResponseBodyAsync(buffer);
            buffer.Position = 0;
            await buffer.CopyToAsync(originalBody);
            await originalBody.FlushAsync();

            await PersistAsync(context, requestBody, responseBody, stopwatch.ElapsedMilliseconds);
        }
    }

    private static async Task<string?> ReadRequestBodyAsync(HttpContext context)
    {
        if (context.Request.ContentLength is null or 0)
        {
            return null;
        }

        var isBodyMethod = HttpMethods.IsPost(context.Request.Method)
            || HttpMethods.IsPut(context.Request.Method)
            || HttpMethods.IsPatch(context.Request.Method);
        if (!isBodyMethod)
        {
            return null;
        }

        context.Request.EnableBuffering();
        using var reader = new StreamReader(context.Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        var body = await reader.ReadToEndAsync();
        context.Request.Body.Position = 0;

        return Truncate(body, MaxBodyChars);
    }

    private static async Task<string?> ReadResponseBodyAsync(Stream buffer)
    {
        using var reader = new StreamReader(buffer, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        var body = await reader.ReadToEndAsync();
        return Truncate(body, MaxBodyChars);
    }

    private async Task PersistAsync(HttpContext context, string? requestBody, string? responseBody, long durationMs)
    {
        try
        {
            var user = context.User;
            Guid? userId = Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : null;
            Guid? apiKeyId = Guid.TryParse(user.FindFirstValue("api_key_id"), out var kid) ? kid : null;
            var partnerName = user.FindFirstValue(ClaimTypes.Name) ?? string.Empty;

            var query = context.Request.QueryString.HasValue
                ? Truncate(context.Request.QueryString.Value!, MaxQueryChars)
                : null;

            var entry = new ApiRequestLog
            {
                UserId = userId,
                ApiKeyId = apiKeyId,
                PartnerName = partnerName,
                Method = context.Request.Method,
                Path = context.Request.Path.Value ?? string.Empty,
                QueryString = query,
                RefId = TryExtractRefId(requestBody),
                RequestBody = requestBody,
                StatusCode = context.Response.StatusCode,
                ResponseBody = responseBody,
                IpAddress = context.Connection.RemoteIpAddress?.ToString(),
                DurationMs = durationMs,
                IsError = context.Response.StatusCode >= 400
            };

            var db = context.RequestServices.GetRequiredService<AppDbContext>();
            db.ApiRequestLogs.Add(entry);
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Gagal menyimpan ApiRequestLog untuk {Path}", context.Request.Path);
        }
    }

    private static string? TryExtractRefId(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (string.Equals(prop.Name, "refId", StringComparison.OrdinalIgnoreCase) &&
                    prop.Value.ValueKind == JsonValueKind.String)
                {
                    var value = prop.Value.GetString();
                    return string.IsNullOrWhiteSpace(value) ? null : Truncate(value, 100);
                }
            }
        }
        catch (JsonException)
        {
            // Body bukan JSON valid (mis. terpotong) — abaikan.
        }

        return null;
    }

    private static string? Truncate(string? value, int maxChars)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        return value.Length <= maxChars ? value : string.Concat(value.AsSpan(0, maxChars), "...(truncated)");
    }
}
