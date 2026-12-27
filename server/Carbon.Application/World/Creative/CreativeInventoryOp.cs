// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Creative;

/// <summary>
/// Inventory mutation operation requested by the Creative Mode catalog UI (ADR-078).
/// </summary>
internal enum CreativeInventoryOp : byte
{
    /// <summary>Merges or inserts the requested item stack into hotbar/backpack slots without ground overflow.</summary>
    AddToBag = 0,

    /// <summary>Sets the specified <c>TargetSlot</c> (<c>0..41</c>) directly, or clears it when <c>ItemId == 0</c>.</summary>
    SetSlot = 1,

    /// <summary>Clears all hotbar and backpack slots (<c>0..35</c>), leaving armor and accessories intact.</summary>
    ClearBackpack = 2,
}
