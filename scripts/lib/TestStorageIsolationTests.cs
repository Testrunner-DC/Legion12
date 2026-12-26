using Xunit;

namespace TwelveLegions.TestInfrastructure;

public sealed class TestStorageIsolationTests
{
    [Fact]
    public void SupervisedRun_DotnetTemporaryFilesStayWithinOwnedRoot()
    {
        var ownedRoot = Environment.GetEnvironmentVariable("L12_TEST_TEMP_ROOT");
        // Direct developer test runs have no supervisor. Both full CI projects
        // and the Batch/Release wrappers set this value before creating hosts.
        if (string.IsNullOrEmpty(ownedRoot)) return;
        var expected = Path.GetFullPath(ownedRoot).TrimEnd(Path.DirectorySeparatorChar);
        var actual = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar);
        Assert.Equal(expected, actual);
        var probe = Path.GetTempFileName();
        try
        {
            Assert.Equal(expected, Path.GetDirectoryName(Path.GetFullPath(probe)));
            File.WriteAllText(probe, "synthetic isolation probe");
            Assert.Equal("synthetic isolation probe", File.ReadAllText(probe));
        }
        finally { File.Delete(probe); }
    }

    [Fact]
    public async Task Cleanup_RetriesOnlyTransientLocksAndSurfacesPersistentFailures()
    {
        int attempts = 0;
        await DeleteFixtureAsync(() => {
            if (++attempts < 3) throw new IOException("in use", unchecked((int)0x80070020));
        });
        Assert.Equal(3, attempts);
        attempts = 0;
        await Assert.ThrowsAsync<IOException>(() => DeleteFixtureAsync(() => {
            attempts++;
            throw new IOException("other error");
        }));
        Assert.Equal(1, attempts);
        attempts = 0;
        await Assert.ThrowsAsync<IOException>(() => DeleteFixtureAsync(() => {
            attempts++;
            throw new IOException("locked", unchecked((int)0x80070021));
        }));
        Assert.Equal(6, attempts);
    }

    // Retry the fixture's own idempotent deletion only, after disposal. Never retry a test.
    internal static async Task DeleteFixtureAsync(Action delete, bool waitForMatchDatabase = false)
    {
        // A just-closed match DB can remain busy beyond 775 ms on Windows.
        // Only its owner opts into two more delays (800 + 1600 ms).
        int retries = waitForMatchDatabase ? 7 : 5;
        for (var attempt = 0; ; attempt++)
        {
            try { delete(); return; }
            catch (IOException e) when (attempt < retries &&
                e.HResult is unchecked((int)0x80070020) or unchecked((int)0x80070021))
            {
                await Task.Delay(25 << attempt);
            }
        }
    }
}
