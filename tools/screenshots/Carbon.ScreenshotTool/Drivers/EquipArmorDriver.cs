// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// Screenshot driver for plain worn armour (<c>CARBON_EQUIP_ARMOR=1</c>): moves the iron armour in the bag to its
/// equipment slots with REAL inventory requests, so the server validates each move and replicates the look to other
/// players. The capture waits until all four pieces are worn.
/// </summary>
/// <param name="setup">What the drivers are built from.</param>
internal sealed class EquipArmorDriver(CaptureSetup setup) : CaptureDriver
{
    private const int FramesBetweenRequests = 10;
    private const int GiveUpFrame = 900;

    private static readonly (ushort Slot, uint ItemId)[] s_pieces =
    [
        (PlayerInventoryLayout.HeadSlot, StarterGameCatalog.IronHelmet),
        (PlayerInventoryLayout.ChestSlot, StarterGameCatalog.IronChestplate),
        (PlayerInventoryLayout.LegsSlot, StarterGameCatalog.IronLeggings),
        (PlayerInventoryLayout.FeetSlot, StarterGameCatalog.IronBoots),
    ];

    private readonly bool _active = setup.Words.EquipArmor;
    private readonly IWorldSession _session = setup.Session;
    private int _wornFrame = -1;

    /// <summary>Gets whether a capture should wait for the armour (up to a safety frame).</summary>
    /// <param name="frame">Rendered frame count.</param>
    /// <returns><see langword="true"/> until the armour has been worn for a few frames.</returns>
    public bool IsDressing(int frame) => _active && frame < GiveUpFrame && (_wornFrame < 0 || frame < _wornFrame + 300);

    public override bool IsCaptureWaiting(in CaptureFrame view) => this.IsDressing(view.Frame);

    /// <summary>Gets what the driver was asked to do and has not, or <see langword="null"/>.</summary>
    public override string? Failure => _active && _wornFrame < 0 ? "the worn armour" : null;

    /// <summary>Advances the driver one frame.</summary>
    public override void Update(int frame)
    {
        if (!_active || _wornFrame >= 0 || frame % FramesBetweenRequests != 0)
        {
            return;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(slots);
        bool worn = true;
        foreach ((ushort slot, uint itemId) in s_pieces)
        {
            if (slots[slot].ItemId == itemId)
            {
                continue;
            }

            worn = false;
            for (ushort bag = 0; bag < PlayerInventoryLayout.BagLimit; bag++)
            {
                if (slots[bag].ItemId == itemId)
                {
                    _ = _session.Bag.TryMoveInventorySlot(bag, slot);
                    return;
                }
            }
        }

        if (worn)
        {
            _wornFrame = frame;
            Console.WriteLine("[Equip] iron armour worn");
        }
    }
}
