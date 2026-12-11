using System;
using System.IO;
using System.Threading.Tasks;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

/// <summary>
/// BUG-20261201-0e8ff2ca / e34e5ebe：好友房启用运营禁限卡时，曾因"没有合法官方预组"直接拒绝建房的提示。
/// 现行为：官方预组只是默认值，全部预组都不合规时房间仍然建立（TryDefaultPresetIndexes 失败 → deckIndex -1），
/// 由玩家自选合法牌组，只有真正开局时才按各自牌组校验。
/// </summary>
public sealed class FriendlyRoomUnderFullBanListTests
{
    [Fact]
    public async Task FriendlyRoomIsStillCreatedWhenEveryPresetDeckIsBanned()
    {
        await using var f = await AdminWorkbenchTimingTests.Fixture.Create(false);
        var store = f.Store;
        var admin = store.Login("Admin", "L12master").Account!;
        var initial = store.OperationsConfig(admin);

        // 把所有官方预组都会用到的牌全部禁掉：任意预组都不再合规。
        var banned = new System.Collections.Generic.List<L12CardRestrictionConfig>();
        var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
        // 禁限表不允许重复的主宰/卡牌组合，先去重。
        var seen = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var deck in catalog.PresetDecks)
        foreach (var cardId in deck.CardIds)
            if (seen.Add(cardId)) banned.Add(new L12CardRestrictionConfig(cardId, 0, "season ban"));
        var changed = initial.Config with { CardRestrictions = banned.ToArray() };
        var applied = store.ApplyOperationsConfig(admin, changed, initial.Version, "ban all preset cards",
            new L12AdminAuditContext("friendly-room-ban", RequestMethod: "TEST", RequestPath: "/test"));
        Assert.True(applied.Applied);

        var target = store.Authenticate("Bearer " + f.PlayerToken)!;
        await using var recorder = new MatchRecorder(Path.Combine(Path.GetDirectoryName(f.MirrorPath)!, "friendly-ban-games.db"));
        await recorder.InitializeAsync();
        var manager = new L12RoomManager(catalog, recorder, store, () => DateTimeOffset.UtcNow);
        var session = Guid.NewGuid();
        manager.Connect(session, target.Id, target.Username);

        var created = manager.CreateRoom(session, new L12RoomOptions
        {
            Spectating = "public",
            DisasterMode = "none",
            UseCardRestrictions = true,
        });
        // 房间确实建立：建房成功后会立刻把房间状态广播给房主。
        Assert.NotEmpty(created);
    }
}
