using System.Linq;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

/// <summary>
/// 观战视角：点谁的对局，谁就在下方。快照的 You 必须等于被观战者的索引。
/// </summary>
public sealed class SpectatorPerspectiveRegressionTests
{
    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12GameEngine Create(int seed)
    {
        var game = new L12GameEngine(Catalog, "spectator-perspective", "SP", seed, ["甲", "乙"],
            [Catalog.DeckAt(0), Catalog.DeckAt(0)], skipPreparation: true);
        game.State.ActivePlayer = 0;
        game.State.FirstPlayer = 0;
        game.State.Round = 2;
        game.State.TurnSerial = 3;
        game.State.Phase = L12Phase.Main;
        return game;
    }

    [Fact]
    public void SpectatorSnapshotPutsTheWatchedPlayerAtTheBottom()
    {
        var game = Create(9901);
        // 视角是内部实现细节（内核端口表面被架构契约冻结），通过反射设置。
        var property = typeof(L12GameEngine).GetProperty("SpectatorPerspective",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(property);
        property.SetValue(game, 1);
        Assert.Equal(1, game.SnapshotForSpectator().You);
        property.SetValue(game, 0);
        Assert.Equal(0, game.SnapshotForSpectator().You);
    }

    [Fact]
    public void SpectatorSnapshotWithoutPerspectiveKeepsTheLegacySide()
    {
        var game = Create(9902);
        Assert.Equal(0, game.SnapshotForSpectator().You);
    }
}
