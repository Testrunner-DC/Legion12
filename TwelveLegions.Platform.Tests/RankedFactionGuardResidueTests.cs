using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

/// <summary>
/// BUG-20261201-1521536b：派系切换守卫 CanChangeRankedFaction 用"存在性"判定，
/// 只要任一会话挂着 RoomCode 就阻塞，不区分房间是否还存在/是否已结算。
/// 这里构造真实的残留状态：会话上保留一个已不存在的房间号（房间被移除后未清理会话），
/// 玩家此时在大厅，必须允许切换派系。
/// </summary>
public sealed class RankedFactionGuardResidueTests
{
    private static readonly FieldInfo SessionsField = typeof(L12RoomManager)
        .GetField("_sessions", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static object SessionFor(L12RoomManager manager, Guid sessionId)
    {
        var dictionary = (IEnumerable)SessionsField.GetValue(manager)!;
        foreach (var entry in dictionary)
        {
            var key = (Guid)entry.GetType().GetProperty("Key")!.GetValue(entry)!;
            if (key == sessionId) return entry.GetType().GetProperty("Value")!.GetValue(entry)!;
        }
        throw new InvalidOperationException("session not found: " + sessionId);
    }

    [Fact]
    public async Task SessionPointingAtARemovedRoomDoesNotBlockFactionChange()
    {
        await using var f = await AdminWorkbenchTimingTests.Fixture.Create(false);
        var target = f.Store.Authenticate("Bearer " + f.PlayerToken)!;
        var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
        await using var recorder = new MatchRecorder(
            Path.Combine(Path.GetDirectoryName(f.MirrorPath)!, "faction-guard-games.db"));
        await recorder.InitializeAsync();
        var now = DateTimeOffset.UtcNow;
        var manager = new L12RoomManager(catalog, recorder, f.Store, () => now);

        var session = Guid.NewGuid();
        manager.Connect(session, target.Id, target.Username);

        // 残留：会话上留着已不存在的房间号（房间已被移除，但会话未清理）。
        var sessionObject = SessionFor(manager, session);
        sessionObject.GetType().GetProperty("RoomCode")!.SetValue(sessionObject, "GONE01");

        Assert.True(manager.CanChangeRankedFaction(target.Id),
            "房间已被移除的残留 RoomCode 不应把大厅玩家挡在派系切换之外");
    }
}
