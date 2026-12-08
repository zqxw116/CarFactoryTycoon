using System;
// Draft only: inbound pallets provide reusable loading credits, not per-part stock.
internal sealed class InboundBatchGate
{
    readonly int palletLoads, lowWater, maxLoads;
    int credits;
    bool inFlight;
    uint generation;

    public InboundBatchGate(int initialLoads, int palletLoads, int lowWater, int maxLoads)
    {
        this.maxLoads = Math.Max(1, maxLoads);
        this.palletLoads = Math.Max(1, Math.Min(palletLoads, this.maxLoads));
        this.lowWater = Math.Max(0, Math.Min(lowWater, this.maxLoads - 1));
        credits = Math.Max(0, Math.Min(initialLoads, this.maxLoads));
    }
    public bool ShouldDispatch => !inFlight && credits <= lowWater;
    public bool TryBeginTrip(out uint ticket)
    {
        ticket = 0;
        if (!ShouldDispatch) return false;
        inFlight = true;
        ticket = ++generation;
        return true;
    }
    public void CompleteTrip(uint ticket)
    {
        if (!inFlight || ticket != generation) return;
        inFlight = false;
        AddPallet();
    }
    public void AddPallet() => credits = Math.Min(maxLoads, credits + palletLoads);
    public void CancelTrip(uint ticket)
    {
        if (inFlight && ticket == generation) inFlight = false;
    }
    public bool TryConsume()
    {
        if (credits <= 0) return false;
        credits--;
        return true;
    }
}

