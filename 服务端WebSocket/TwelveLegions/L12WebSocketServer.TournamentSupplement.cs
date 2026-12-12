using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace TwelveLegions.Server;

public sealed partial class L12WebSocketServer
{
    private sealed record SupplementRequest(long ExpectedVersion, string? IdempotencyKey, string? Reason, int? Minutes);
    private sealed record SupplementCommand(string TournamentId, bool Open, int? Minutes, string? Reason);

    private void MapTournamentSupplementRoutes()
    {
        var app = _app ?? throw new InvalidOperationException("赛事服务尚未初始化");
        foreach (var open in new[] { true, false })
        {
            var verb = open ? "open" : "close";
            app.MapPost("/api/tournaments/{id}/supplement/" + verb, (HttpRequest request, string id, SupplementRequest body) =>
            {
                const L12Permission permission = L12Permission.TournamentsManage;
                if (!TryAuthenticate(request, permission, out var authenticated, out var failure)) return failure;
                if (!TryTournamentCommandOptions(request, authenticated.Account, permission, body.IdempotencyKey,
                        body.ExpectedVersion, out var key, out var expected, out failure)) return failure;
                var command = CommandEnvelope(request, authenticated.Account, permission, "tournament.supplement." + verb,
                    $"tournament:{id}", new SupplementCommand(id, open, body.Minutes, body.Reason),
                    key, expected, false, body.Reason);
                var outcome = ExecuteTournamentCommand(command, permission, (current, apply) =>
                    _platform.SetTournamentSupplement(current.Actor, id, open, current.Payload.Minutes, expected,
                        current.AuditContext, apply));
                return TournamentCommandResponse(request, command, outcome, id);
            });
        }
        app.MapPost("/api/tournaments/{id}/supplement/join", (HttpRequest request, string id, TournamentPreCheckInRequest body) =>
        {
            const L12Permission permission = L12Permission.TournamentsRegister;
            if (!TryAuthenticate(request, permission, out var authenticated, out var failure)) return failure;
            if (!TryTournamentCommandOptions(request, authenticated.Account, permission, body.IdempotencyKey,
                    body.ExpectedVersion, out var key, out var expected, out failure)) return failure;
            var payload = new L12TournamentPreCheckInPayload(body.DeckName ?? string.Empty, body.DeckCode ?? string.Empty, body.DeckId);
            var command = CommandEnvelope(request, authenticated.Account, permission, "tournament.supplement.join",
                $"tournament:{id}", payload, key, expected, false, "补录并锁定牌库");
            var outcome = ExecuteTournamentCommand(command, permission, (current, apply) =>
                _platform.JoinTournamentSupplement(current.Actor, id, current.Payload, expected, current.AuditContext, apply));
            return TournamentCommandResponse(request, command, outcome, id);
        });
    }
}
