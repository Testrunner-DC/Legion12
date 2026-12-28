using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace TwelveLegions.Server;

public sealed partial class L12WebSocketServer
{
    private void MapTournamentReadEndpoints(WebApplication app)
    {
        app.MapGet("/api/public/tournaments/summaries", (HttpRequest request, string? section, string? format,
            string? search, int? page, int? pageSize, DateTimeOffset? startFrom, DateTimeOffset? startTo) =>
        {
            // Keep the transport response non-cacheable: tournament visibility can change
            // independently of the short-lived in-process read snapshot.
            request.HttpContext.Response.Headers.CacheControl = "no-store";
            try
            {
                return Results.Ok(_platform.PublicTournamentSummaries(section, format, search,
                    page ?? 1, pageSize ?? 24, startFrom, startTo));
            }
            catch (ArgumentException error)
            {
                return ApiError(request, "invalid_public_tournament_query", error.Message,
                    StatusCodes.Status400BadRequest);
            }
        });
        IResult RankingExplanation(HttpRequest request, L12AccountView? viewer, string code, int round, int first, int second)
        {
            request.HttpContext.Response.Headers.CacheControl = "no-store";
            var result = _platform.TournamentRankingExplanation(viewer, code, round, first, second);
            return result is null
                ? ApiError(request, "ranking_not_found", "当前没有可查看的排名明细", StatusCodes.Status404NotFound)
                : Results.Ok(result);
        }
        app.MapGet("/api/public/tournaments/code/{code}/rank-comparison",
            (HttpRequest request, string code, int round, int first, int second) =>
                RankingExplanation(request, null, code, round, first, second));
        app.MapGet("/api/tournaments/code/{code}/rank-comparison",
            (HttpRequest request, string code, int round, int first, int second) =>
            {
                if (!TryAuthorize(request, L12Permission.TournamentsRead, out var authenticated, out var failure))
                    return failure;
                return RankingExplanation(request, authenticated.Account, code, round, first, second);
            });
        app.MapGet("/api/public/tournaments/code/{code}", (HttpRequest request, string code) =>
        {
            var result = _platform.PublicTournamentByCode(code);
            return result is null
                ? ApiError(request, "tournament_not_found", "赛事不存在", StatusCodes.Status404NotFound)
                : Results.Ok(result);
        });
    }
}
