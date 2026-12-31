// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Economy.Storage;

/// <summary>What the pointer is over in the guild vault window (ADR-085).</summary>
public enum GuildVaultTarget : byte
{
    /// <summary>Nothing active.</summary>
    None = 0,

    /// <summary>Close button.</summary>
    Close = 1,

    /// <summary>A vault slot.</summary>
    VaultSlot = 2,

    /// <summary>A bag slot.</summary>
    BagSlot = 3,

    /// <summary>A donate button.</summary>
    Donate = 4,

    /// <summary>A tab: 0 rooms, 1 log.</summary>
    Tab = 5,

    /// <summary>The button that takes back the question about a donation.</summary>
    Cancel = 6,
}
