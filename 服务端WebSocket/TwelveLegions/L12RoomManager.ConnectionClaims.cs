namespace TwelveLegions.Server;

// Hold the monitor only while accounting for owners/waiters. The asynchronous work
// (including socket fencing, recovery and storage) is serialized per account only.
internal sealed class L12AccountClaimGate
{
    private sealed class Slot
    {
        internal readonly SemaphoreSlim Gate = new(1, 1);
        internal int References;
    }

    private readonly Dictionary<string, Slot> _slots = new(StringComparer.OrdinalIgnoreCase);

    internal async ValueTask<IDisposable> EnterAsync(string accountId, CancellationToken token = default)
    {
        Slot slot;
        lock (_slots)
        {
            if (!_slots.TryGetValue(accountId, out slot!))
                _slots.Add(accountId, slot = new Slot());
            slot.References++;
        }
        try
        {
            await slot.Gate.WaitAsync(token);
            return new Lease(this, accountId, slot);
        }
        catch
        {
            Drop(accountId, slot);
            throw;
        }
    }

    private void Drop(string accountId, Slot slot)
    {
        lock (_slots)
        {
            if (--slot.References == 0)
            {
                _slots.Remove(accountId);
                slot.Gate.Dispose();
            }
        }
    }

    private sealed class Lease(L12AccountClaimGate owner, string accountId, Slot slot) : IDisposable
    {
        private int _disposed;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            slot.Gate.Release();
            owner.Drop(accountId, slot);
        }
    }
}
