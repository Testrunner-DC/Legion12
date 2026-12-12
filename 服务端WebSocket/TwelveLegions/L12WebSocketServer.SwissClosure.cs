using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace TwelveLegions.Server;

public sealed partial class L12WebSocketServer
{
    private sealed record ClosurePreviewRequest(long ExpectedVersion, string Reason);
    private sealed record ClosureRequest(long ExpectedVersion, string Reason, string Proof, string IdempotencyKey);
    private sealed record ClosurePayload(string TournamentId, string Reason, string Proof);

    private void MapSwissClosureRoutes()
    {
        var app = _app ?? throw new InvalidOperationException("赛事服务尚未初始化");
        const L12Permission permission = L12Permission.TournamentsManage;
        app.MapPost("/api/tournaments/{id}/swiss-closure/preview", (HttpRequest request, string id,
            ClosurePreviewRequest body) =>
        {
            if (!TryAuthenticate(request, permission, out var authenticated, out var failure)) return failure;
            var actor = authenticated.Account;
            var preview = TournamentOperation(actor, AuditContext(request, permission), permission,
                () => _platform.PreviewSwissClosure(actor, id, body.ExpectedVersion, body.Reason));
            return preview.Success ? Results.Ok(preview.Value)
                : ApiError(request, preview.Code, preview.Message, preview.StatusCode);
        });
        app.MapPost("/api/tournaments/{id}/swiss-closure", (HttpRequest request, string id, ClosureRequest body) =>
        {
            if (!TryAuthenticate(request, permission, out var authenticated, out var failure)) return failure;
            if (!TryTournamentCommandOptions(request, authenticated.Account, permission, body.IdempotencyKey,
                    body.ExpectedVersion, out var key, out var expected, out failure)) return failure;
            var command = CommandEnvelope(request, authenticated.Account, permission, "tournament.swiss-close",
                $"tournament:{id}", new ClosurePayload(id, body.Reason, body.Proof), key, expected, false, body.Reason);
            var outcome = ExecuteTournamentCommand(command, permission, (current, apply) =>
                _platform.CloseSwissEarly(current.Actor, current.Payload.TournamentId, expected,
                    current.Payload.Reason, current.Payload.Proof, current.AuditContext, apply));
            return TournamentCommandResponse(request, command, outcome, id);
        });
    }
}
