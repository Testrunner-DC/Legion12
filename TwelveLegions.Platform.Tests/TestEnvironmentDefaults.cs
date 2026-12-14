using System.Runtime.CompilerServices;
using TwelveLegions.Server;

namespace TwelveLegions.Platform.Tests;

// 见 L12PlatformStore.EligibilityGateEnabled：既有用例按历史语义（player 可直接建赛）运行，
// 赛事资质门槛由专门的用例显式开启验证。
internal static class TestEnvironmentDefaults
{
    [ModuleInitializer]
    internal static void Apply()
    {
        // Test servers use ephemeral ports and never need LAN access.
        Environment.SetEnvironmentVariable("L12_LISTEN_HOST", "127.0.0.1");
        L12PlatformStore.EligibilityGateEnabled = false;
    }
}
