using System.Collections;
using System.Reflection;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

public sealed class MatchStartPublicationTests
{
    [Theory]
    [InlineData("before-match-start-commit")]
    [InlineData("after-match-start-commit")]
    [InlineData("unavailable-readback")]
    public async Task RecoveryOnlyPublishesCommittedGames(string fault)
    {
        var file = Path.Combine(Path.GetTempPath(), "start-" + Guid.NewGuid().ToString("N"), "matches.db");
        await using var recorder = new MatchRecorder(file);
        await recorder.InitializeAsync();
        var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
        var manager = new L12RoomManager(catalog, recorder);
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        manager.Connect(a, "anonymous-start-a", "甲");
        manager.Connect(b, "anonymous-start-b", "乙");
        var code = JsonSerializer.SerializeToElement(manager.CreateRoom(a,
            new L12RoomOptions { Spectating = "public", DisasterMode = "none" })[0].Payload,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)).GetProperty("roomCode").GetString()!;
        manager.JoinRoom(b, code);
        await manager.SetReadyAsync(a, true);
        var rooms = (IEnumerable)typeof(L12RoomManager).GetField("_rooms",
            BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(manager)!;
        var pair = rooms.Cast<object>().Single();
        var room = pair.GetType().GetProperty("Value")!.GetValue(pair)!;
        L12GameEngine? Game() => (L12GameEngine?)room.GetType().GetProperty("Game")!.GetValue(room);
        var injected = false;
        recorder.StorageFailureInjector = stage =>
        {
            if (stage == "before-match-start-commit") Assert.Null(Game());
            if (stage == fault || fault == "unavailable-readback" &&
                stage is "after-match-start-commit" or "before-start-readback")
            {
                injected = true;
                throw new IOException("injected start failure");
            }
        };
        if (fault == "before-match-start-commit")
        {
            await Assert.ThrowsAsync<IOException>(() => manager.SetReadyAsync(b, true));
            Assert.Null(Game());
            Assert.DoesNotContain(await manager.RecoveryStateAsync(b), m => m.IsGameState);
            Assert.DoesNotContain(await manager.RecoveryStateWithAckAsync(a), m => m.IsGameState);
            recorder.StorageFailureInjector = null;
            Assert.DoesNotContain(await manager.SetReadyAsync(a, true), m => m.IsGameState);
            Assert.Contains(await manager.SetReadyAsync(b, true), m => m.IsGameState);
        }
        else if (fault == "unavailable-readback")
        {
            await Assert.ThrowsAnyAsync<IOException>(() => manager.SetReadyAsync(b, true));
            Assert.Null(Game());
            await Assert.ThrowsAnyAsync<IOException>(() => manager.RecoveryStateAsync(a));
            Assert.Null(Game());
            recorder.StorageFailureInjector = null;
            manager.Disconnect(a);
            a = Guid.NewGuid();
            Assert.True((await manager.ConnectAsync(a, "anonymous-start-a", "甲")).Recovered);
            Assert.Contains(await manager.RecoveryStateWithAckAsync(a), m => m.IsGameState);
        }
        else
        {
            Assert.Contains(await manager.SetReadyAsync(b, true), m => m.IsGameState);
        }
        Assert.True(injected);
        Assert.Contains(await manager.RecoveryStateWithAckAsync(b), m => m.IsGameState);
        var game = Assert.IsType<L12GameEngine>(Game());
        var checkpoint = await recorder.LoadLatestCheckpointAsync(game.State.MatchId);
        Assert.NotNull(checkpoint);
        Assert.Equal(0, checkpoint.Sequence);
        Assert.Equal(game.ComputeStateHash(), checkpoint.StateHash);
        await using var connection = new SqliteConnection($"Data Source={file};Pooling=False");
        await connection.OpenAsync();
        var query = connection.CreateCommand();
        query.CommandText = "SELECT COUNT(*) FROM matches";
        Assert.Equal(1L, await query.ExecuteScalarAsync());
    }
}
