using FosolHat.Domain.Common;

namespace FosolHat.Domain.Fulfillment;

/// <summary>
/// A crate packed for a <see cref="Delivery"/>, known by the code on its pre-printed QR sticker.
/// Stickers are reused week after week, so a code is unique only within a cycle. Created only through <see cref="Delivery.AddCrate"/>.
/// </summary>
public class Crate : Entity
{
    // Needed by EF Core to load crates from the database.
    private Crate()
    {
        QrCode = "";
    }

    // Internal: only Delivery adds crates.
    internal Crate(Guid cycleId, string qrCode, Guid packedByUserId, DateTimeOffset now)
    {
        CycleId = cycleId;
        QrCode = qrCode;
        PackedByUserId = packedByUserId;
        PackedAt = now;
    }

    /// <summary>The delivery's cycle, copied in so the database can keep codes unique per cycle.</summary>
    public Guid CycleId { get; private set; }

    /// <summary>The code on the QR sticker, in capital letters (e.g. "FH-000123").</summary>
    public string QrCode { get; private set; }

    /// <summary>The hub agent who packed it.</summary>
    public Guid PackedByUserId { get; private set; }

    public DateTimeOffset PackedAt { get; private set; }

    /// <summary>When the hub agent scanned it onto the truck, or null while it isn't loaded.</summary>
    public DateTimeOffset? LoadedAt { get; private set; }

    // Internal: only Delivery (through Shipment) loads and unloads crates.
    internal void MarkLoaded(DateTimeOffset now)
    {
        // Scanning the same crate twice is normal at a busy truck: the first scan time is kept.
        if (LoadedAt == null)
        {
            LoadedAt = now;
        }
    }

    internal void ClearLoaded()
    {
        LoadedAt = null;
    }
}
