using System.Collections.Generic;
// One lease per approaching/passing vehicle; a release never clears another vehicle's hold.
public sealed class WarehouseDoorLeases
{
    public readonly struct Lease
    {
        internal readonly WarehouseDoorLeases Owner;
        internal readonly long Id;
        internal Lease(WarehouseDoorLeases owner, long id) { Owner = owner; Id = id; }
    }
    readonly HashSet<long> holders = new HashSet<long>();
    long next;
    public bool Held => holders.Count != 0;
    public Lease Acquire()
    {
        do { unchecked { next++; } } while (next == 0 || holders.Contains(next));
        holders.Add(next);
        return new Lease(this, next);
    }
    public bool Release(Lease lease) => ReferenceEquals(lease.Owner, this) && holders.Remove(lease.Id);
}
