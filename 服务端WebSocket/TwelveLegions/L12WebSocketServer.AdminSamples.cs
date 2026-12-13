using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace TwelveLegions.Server;

public sealed partial class L12WebSocketServer
{
    // A sample route can only reach an endpoint explicitly opted in below. Routing,
    // permission checks and audit still use the caller's original live session.
    private static readonly object SampleRequest = new();
    private readonly SemaphoreSlim _sampleGate = new(1, 1);
    private AdminSampleData? _samples;

    internal async Task PrepareAdminSamplesAsync(bool isolated, string? profile)
    {
        if (!L12TestRunStorageProfile.AcceptanceDataEnabled(isolated, profile)) return;
        try { _samples = await AdminSampleData.CreateAsync(_catalog, LastCompleteDay()); }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Fail closed for sample traffic. Do not take the entire test entry offline.
            L12Log.Error("program", $"Admin samples unavailable ({ex.GetType().Name}).");
        }
    }

    private static DateOnly LastCompleteDay() => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
    private static AdminSampleData? Sample(HttpRequest request)
        => request.HttpContext.Items[SampleRequest] as AdminSampleData;
    private MatchRecorder AdminRecorder(HttpRequest request) => Sample(request)?.Matches ?? _recorder;
    private L12PlatformStore AdminData(HttpRequest request) => Sample(request)?.Platform ?? _platform;

    private sealed class SampleEndpoint;
    private static readonly SampleEndpoint AllowSample = new();

    private static void ResolveSampleRoute(HttpContext context)
    {
        if (!context.Request.Path.StartsWithSegments("/api/sample-view", out var rest)) return;
        context.Response.Headers.CacheControl = "no-store";
        context.Items[SampleRequest] = true;
        context.Request.Path = "/api" + rest;
    }

    private async Task InvokeSampleAsync(HttpContext context, RequestDelegate next)
    {
        if (!context.Items.ContainsKey(SampleRequest)) { await next(context); return; }
        var request = context.Request;
        if (_samples is null || context.GetEndpoint()?.Metadata.GetMetadata<SampleEndpoint>() is null)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            await context.Response.WriteAsJsonAsync(new { code = "sample_unavailable", message = "验收样本未开放此操作" });
            return;
        }
        // Tournament reads also have a player-facing entry. A revision is a
        // freshness check only, never permission to enter the admin sample.
        if (!TryAuthorize(request, L12Permission.AdminAnalyticsRead, out _, out var denied))
        {
            await denied.ExecuteAsync(context);
            return;
        }
        // Serialize sample operations only. No reset or UTC rollover can close a
        // database under an active reader, nor turn a sample request into a live one.
        await _sampleGate.WaitAsync(context.RequestAborted);
        try
        {
            if (request.Query["sampleRevision"].ToString() != _samples.Revision || _samples.Until != LastCompleteDay())
            {
                context.Response.StatusCode = StatusCodes.Status409Conflict;
                await context.Response.WriteAsJsonAsync(new { code = "sample_changed", message = "验收样本已更新，请重新载入" });
                return;
            }
            context.Items[SampleRequest] = _samples;
            await next(context);
        }
        finally { _sampleGate.Release(); }
    }

    private void MapAdminSamples(WebApplication app)
    {
        if (_samples is null) return;
        app.MapGet("/api/admin/sample-info", (HttpRequest request) => SampleInfoAsync(request, false));
        app.MapPost("/api/admin/sample-reset", (HttpRequest request) => SampleInfoAsync(request, true));
        app.MapGet("/api/admin/sample-decks", (HttpRequest request) =>
        {
            if (!TryAuthorize(request, L12Permission.AdminAccountsRead, out _, out var failure)) return failure;
            if (Sample(request) is not { } data) return Results.NotFound();
            return Results.Ok(data.Platform.SampleDecks());
        }).WithMetadata(AllowSample);
    }

    private async Task<IResult> SampleInfoAsync(HttpRequest request, bool reset)
    {
        request.HttpContext.Response.Headers.CacheControl = "no-store";
        var permission = reset ? L12Permission.AdminAccountStatusWrite : L12Permission.AdminAnalyticsRead;
        if (!TryAuthorize(request, permission, out var session, out var failure)) return failure;
        await _sampleGate.WaitAsync(request.HttpContext.RequestAborted);
        try
        {
            var current = _samples!;
            if (reset && request.Headers.IfMatch.ToString() != $"\"{current.Revision}\"")
                return ApiError(request, "sample_changed", "样本已更新，请重新载入", StatusCodes.Status409Conflict);
            var day = LastCompleteDay();
            if (reset || current.Until != day)
            {
                var next = await AdminSampleData.CreateAsync(_catalog, day);
                _samples = next;
                await current.DisposeAsync();
                current = next;
                _platform.RecordAdminRead(session.Account, permission, "sample", reset ? "reset" : "rollover",
                    "isolated", AuditContext(request, permission), request.HttpContext.RequestAborted);
            }
            return Results.Ok(new
            {
                current.Revision, current.Until, current.Card, season = AdminSampleData.Season,
                cardName = _catalog.Cards[current.Card].NameZh,
                master = _catalog.Cards[_catalog.DeckAt(3).MasterId].NameZh,
                lowMaster = _catalog.Cards[_catalog.DeckAt(4).MasterId].NameZh,
                canReset = L12Authorization.HasPermission(session.Account, L12Permission.AdminAccountStatusWrite)
            });
        }
        finally { _sampleGate.Release(); }
    }
}
