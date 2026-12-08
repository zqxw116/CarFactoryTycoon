using System;

// Background inventory only: does not alter game supply credits or rewards.
public sealed class WarehouseRackInventory<T> where T : class
{
    readonly T[] cargo;
    readonly WarehouseSlots state;
    public WarehouseRackInventory(T[] initial)
    {
        if (initial == null) throw new ArgumentNullException(nameof(initial));
        cargo = (T[])initial.Clone();
        var occupied = new bool[cargo.Length];
        for (int i = 0; i < cargo.Length; i++) occupied[i] = cargo[i] != null;
        state = new WarehouseSlots(occupied);
    }
    public WarehouseSlots.Ticket Reserve(bool put, Func<int, bool> reach, int choice) => state.Reserve(put, reach, choice);
    public WarehouseSlots.Ticket ReserveAt(bool put, int slot) => state.ReserveAt(put, slot);
    public T CargoAt(int slot) => cargo[slot];
    public bool Deposit(WarehouseSlots.Ticket ticket, T item)
    {
        if (item == null || !ticket.Valid || ticket.Slot < 0 || ticket.Slot >= cargo.Length || cargo[ticket.Slot] != null) return false;
        if (!state.Commit(ticket)) return false;
        cargo[ticket.Slot] = item;
        return true;
    }
    public T Pickup(WarehouseSlots.Ticket ticket)
    {
        if (!ticket.Valid || ticket.Slot < 0 || ticket.Slot >= cargo.Length || cargo[ticket.Slot] == null) return null;
        if (!state.Commit(ticket)) return null;
        var item = cargo[ticket.Slot];
        cargo[ticket.Slot] = null;
        return item;
    }
    public bool Cancel(WarehouseSlots.Ticket ticket) => state.Cancel(ticket);
}
