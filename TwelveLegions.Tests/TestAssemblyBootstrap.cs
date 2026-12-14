using System.Runtime.CompilerServices;
using TwelveLegions.Server;

namespace TwelveLegions.Tests;

internal static class TestAssemblyBootstrap
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        // Local HTTP fixtures must not bind a testhost to all network interfaces.
        Environment.SetEnvironmentVariable("L12_LISTEN_HOST", "127.0.0.1");
        // 历史卡效测试聚焦结算结果，不逐一模拟没有任何合法响应时的两次匿名让过。
        // 信息隐藏专项测试可在构造引擎时显式传入 autoPassEmptyResponses: false。
        L12GameEngine.AutoPassEmptyResponsesByDefault = true;
    }
}
