using System;
using System.Collections.Generic;

// Background stock only. No game inventory, credits or delivery rewards are touched.
public sealed class WarehouseSlots
{
    public readonly struct Ticket
    {
        internal readonly long Id;
        internal readonly WarehouseSlots Owner;
        public readonly int Slot;
        public bool Valid => Id != 0;
        internal Ticket(WarehouseSlots owner, int slot, long id) { Owner = owner; Slot = slot; Id = id; }
    }
    readonly bool[] occupied;
    readonly long[] reserved;
    readonly bool[] storing;
    long nextId;
    public int Count => occupied.Length;
    public bool IsOccupied(int slot) => occupied[slot];
    public WarehouseSlots(bool[] initial)
    {
        if (initial == null) throw new ArgumentNullException(nameof(initial));
        occupied = (bool[])initial.Clone();
        reserved = new long[initial.Length];
        storing = new bool[initial.Length];
    }
    // Caller supplies a uniform random index; only reachable and unreserved slots compete.
    public Ticket Reserve(bool store, Func<int, bool> reachable, int choice)
    {
        if (reachable == null) throw new ArgumentNullException(nameof(reachable));
        var candidates = new List<int>();
        for (int i = 0; i < occupied.Length; i++)
            if (reserved[i] == 0 && occupied[i] != store && reachable(i)) candidates.Add(i);
        if (candidates.Count == 0) return default;
        int index = ((choice % candidates.Count) + candidates.Count) % candidates.Count;
        int slot = candidates[index];
        if (++nextId == 0) ++nextId;
        reserved[slot] = nextId;
        storing[slot] = store;
        return new Ticket(this, slot, nextId);
    }
    public Ticket ReserveAt(bool store, int slot)
    {
        if (slot < 0 || slot >= Count || reserved[slot] != 0 || occupied[slot] == store) return default;
        if (++nextId == 0) ++nextId;
        reserved[slot] = nextId;
        storing[slot] = store;
        return new Ticket(this, slot, nextId);
    }
    bool Owns(Ticket ticket) => ticket.Valid && ReferenceEquals(ticket.Owner, this) && ticket.Slot >= 0 && ticket.Slot < Count && reserved[ticket.Slot] == ticket.Id;
    public bool Commit(Ticket ticket)
    {
        if (!Owns(ticket)) return false;
        occupied[ticket.Slot] = storing[ticket.Slot];
        reserved[ticket.Slot] = 0;
        return true;
    }
    public bool Cancel(Ticket ticket)
    {
        if (!Owns(ticket)) return false;
        reserved[ticket.Slot] = 0;
        return true;
    }
}

