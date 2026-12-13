// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items;

/// <summary>
/// Well-known sentinel values and slot indices for Cosmetic Wardrobe armor overrides (ADR-079).
/// </summary>
public static class CosmeticSlotIds
{
    /// <summary>No cosmetic override: render the underlying equipped armor piece and its forge/enchant glow.</summary>
    public const ushort None = 0;

    /// <summary>Hide the armor slot visually while keeping 100% of the underlying equipped armor stats.</summary>
    public const ushort Hidden = ushort.MaxValue;

    /// <summary>Wardrobe slot index for Head armor.</summary>
    public const byte HeadSlotIndex = 0;

    /// <summary>Wardrobe slot index for Chest armor.</summary>
    public const byte ChestSlotIndex = 1;

    /// <summary>Wardrobe slot index for Legs armor.</summary>
    public const byte LegsSlotIndex = 2;

    /// <summary>Wardrobe slot index for Feet armor.</summary>
    public const byte FeetSlotIndex = 3;

    /// <summary>Total number of cosmetic armor slots.</summary>
    public const byte SlotCount = 4;

    /// <summary>
    /// Resolves the visual item ID to render for a given equipped armor slot and cosmetic override.
    /// </summary>
    /// <param name="equippedItemId">The real equipped armor item ID (or <c>0</c> if empty).</param>
    /// <param name="cosmeticOverrideId">The cosmetic override (<see cref="None"/>, <see cref="Hidden"/>, or vanity item ID).</param>
    /// <returns>The item ID to render visually (<c>0</c> when hidden or empty).</returns>
    public static ushort ResolveVisualItemId(ushort equippedItemId, ushort cosmeticOverrideId) =>
        cosmeticOverrideId switch
        {
            None => equippedItemId,
            Hidden => 0,
            _ => cosmeticOverrideId,
        };
}
