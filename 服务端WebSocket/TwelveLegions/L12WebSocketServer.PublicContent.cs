using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace TwelveLegions.Server;

public sealed partial class L12WebSocketServer
{
    private void MapPublicContentEndpoints(WebApplication app)
    {
        app.MapGet("/api/content", (HttpRequest request) =>
        {
            var keys = request.Query["key"].Where(key => _platform.IsContentKeyAllowed(key)).Distinct(StringComparer.OrdinalIgnoreCase);
            return Results.Ok(_platform.PublicContents(keys!));
        });
        app.MapGet("/api/content/{key}", (string key) =>
        {
            var content = _platform.PublicContents([key]);
            return Results.Ok(new
            {
                key,
                value = content.Values.GetValueOrDefault(key, string.Empty),
                content.ObservedAt,
                content.NextRuleTransitionAt,
            });
        });
        app.MapGet("/api/site/home", () => Results.Ok(_platform.PublicSiteHome()));
        app.MapGet("/api/site/home-summary", (HttpRequest request) =>
        {
            request.HttpContext.Response.Headers.CacheControl = "public,max-age=15,stale-while-revalidate=60";
            return Results.Ok(_platform.PublicSiteHomeSummary());
        });
        app.MapGet("/api/site/categories", (string? kind) => Results.Ok(_platform.PublicSiteCategories(kind)));
        app.MapGet(L12SharePage.Endpoint, (HttpRequest request) =>
        {
            var path = request.Headers[L12SharePage.OriginalPathHeader].FirstOrDefault()
                ?? request.Query["path"].FirstOrDefault() ?? "/";
            try
            {
                request.HttpContext.Response.Headers.CacheControl = "public,max-age=60,must-revalidate";
                request.HttpContext.Response.Headers["X-Content-Type-Options"] = "nosniff";
                return Results.Content(L12SharePage.RenderDeploymentPage(_platform, path),
                    "text/html; charset=utf-8", Encoding.UTF8);
            }
            catch (IOException)
            {
                return Results.Problem("站点页面入口暂时不可用", statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        });
        app.MapGet("/api/site/media/{id}/{variant}/{fileName}", (HttpRequest request, string id,
            string variant, string fileName, int? w) =>
        {
            var file = _platform.ResolveSiteMediaFile(id, variant, fileName);
            if (file is null) return Results.NotFound();
            request.HttpContext.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
            request.HttpContext.Response.Headers["X-Content-Type-Options"] = "nosniff";
            // NET：按 ?w= 出宽度变体（吸附到 480/768/1280/1920），避免把 2000px 原图塞给 1280 视口。
            if (w is > 0)
            {
                var width = L12SiteMediaResizer.NormalizeWidth(w.Value);
                var resized = L12SiteMediaResizer.Resize(file.Path, file.Hash, width);
                if (resized is not null)
                {
                    request.HttpContext.Response.Headers.ETag = $"\"{file.Hash}-w{width}\"";
                    return Results.Bytes(resized, file.ContentType);
                }
            }
            request.HttpContext.Response.Headers.ETag = $"\"{file.Hash}\"";
            return Results.File(file.Path, file.ContentType, enableRangeProcessing: false);
        });
        app.MapGet("/api/articles", (string? category, string? search, int? limit, string? kind) =>
            Results.Ok(_platform.PublicArticles(category, search, limit ?? 100, kind ?? "news")));
        app.MapGet("/api/articles/summaries", (string? category, string? search, int? limit, string? kind) =>
            Results.Ok(_platform.PublicArticleSummaries(category, search, limit ?? 100, kind ?? "news")));
        app.MapGet("/api/articles/by-key/{id}", (string id) =>
            _platform.PublicArticle(id) is { } article ? Results.Ok(article) : Results.NotFound());
    }
}
