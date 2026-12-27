// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.GuildVault.S2C;

namespace Carbon.Contracts.Social.GuildVault;

/// <summary>Outcome of a vault request, sent in <see cref="GuildVaultChangedEvent"/> and localized by the client.</summary>
public enum GuildVaultResult : byte
{
    /// <summary>Done (also used for the pushes to other viewers).</summary>
    Ok = 0,

    /// <summary>The sender is in no guild.</summary>
    NotInGuild = 1,

    /// <summary>The sender is not at the guild chest.</summary>
    OutOfReach = 2,

    /// <summary>The sender is dead or has a trade open.</summary>
    Unavailable = 3,

    /// <summary>The named slot no longer holds what the request expected.</summary>
    SlotChanged = 4,

    /// <summary>The vault has no room.</summary>
    VaultFull = 5,

    /// <summary>The bag has no room.</summary>
    BagFull = 6,

    /// <summary>A member joined too recently to withdraw.</summary>
    JoinedTooRecently = 7,

    /// <summary>A member used every withdrawal of the day.</summary>
    DailyLimit = 8,

    /// <summary>Not enough gold.</summary>
    NotEnoughGold = 9,

    /// <summary>The guild is at the highest level; no more gold is taken.</summary>
    MaxLevel = 10,

    /// <summary>The database did not save the change; nothing moved.</summary>
    StorageFailed = 11,

    /// <summary>The request made no sense.</summary>
    Invalid = 12,
}
