// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Identity.Characters;

namespace Carbon.Contracts.Identity.Profiles;

/// <summary>
/// Availability status returned by pre-authentication profile probing (ADR-075).
/// </summary>
public enum ProfileAvailability : byte
{
    /// <summary>The profile name is free for both account registration and hero creation.</summary>
    Available = 0,

    /// <summary>An account already owns this profile name and is currently offline.</summary>
    Registered = 1,

    /// <summary>The account owning this profile name is currently signed into the world.</summary>
    Online = 2,

    /// <summary>A character with this name already exists under another account.</summary>
    NameTaken = 3,

    /// <summary>The submitted name does not satisfy <see cref="CharacterNameRules"/>.</summary>
    InvalidName = 4,

    /// <summary>Client protocol version is incompatible with server protocol.</summary>
    ProtocolMismatch = 5,

    /// <summary>The account is banned, singleplayer mode blocked the check, or the client address is throttled.</summary>
    Locked = 6,
}
