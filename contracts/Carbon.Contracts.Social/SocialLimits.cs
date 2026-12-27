// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Guilds.C2S;
using Carbon.Contracts.Social.Guilds.S2C;

namespace Carbon.Contracts.Social;

/// <summary>Limits of friends and guilds (ADR-060), shared so the client shows what the server enforces.</summary>
public static class SocialLimits
{
    /// <summary>The most members of a party (ADR-101).</summary>
    public const int MaxPartyMembers = 5;

    /// <summary>The longest character name a party request may carry.</summary>
    public const int MaxPartyTargetLength = 64;

    /// <summary>Most party pings the server relays for one member within <see cref="PartyPingWindowSeconds"/> (ADR-122).</summary>
    public const int PartyPingsPerWindow = 3;

    /// <summary>The window of <see cref="PartyPingsPerWindow"/>, in seconds.</summary>
    public const int PartyPingWindowSeconds = 5;

    /// <summary>How long a client shows a party ping, in seconds.</summary>
    public const int PartyPingShownSeconds = 15;

    /// <summary>The farthest tile from the origin, on either axis, a party ping may name.</summary>
    public const int MaxPartyPingTile = 1_000_000;

    /// <summary>Most friends one character has.</summary>
    public const int MaxFriends = 100;

    /// <summary>Most members one guild has.</summary>
    public const int MaxGuildMembers = 50;

    /// <summary>Shortest guild name, in letters after cleaning.</summary>
    public const int MinGuildNameLength = 3;

    /// <summary>Longest guild name, in UTF-16 code units after cleaning.</summary>
    public const int MaxGuildNameLength = 20;

    /// <summary>Shortest guild tag (ASCII letters or digits).</summary>
    public const int MinGuildTagLength = 2;

    /// <summary>Longest guild tag (ASCII letters or digits), drawn before member names.</summary>
    public const int MaxGuildTagLength = 4;

    /// <summary>Longest guild notice (MOTD) in UTF-16 code units after cleaning (ADR-066).</summary>
    public const int MaxGuildNoticeLength = 160;

    /// <summary>Most pending join applications one guild holds at once (ADR-066).</summary>
    public const int MaxGuildApplicationsPerGuild = 30;

    /// <summary>Most pending join applications one character may have open at once (ADR-066).</summary>
    public const int MaxPendingApplicationsPerPlayer = 5;

    /// <summary>Guild entries returned per page in <see cref="GuildDirectorySync"/> (ADR-066).</summary>
    public const int GuildDirectoryPageSize = 20;

    /// <summary>Longest search query accepted by <see cref="GuildDirectoryRequest"/> (ADR-066).</summary>
    public const int MaxGuildSearchLength = 24;

    /// <summary>Lines of the vault log a guild shows (ADR-085 D6).</summary>
    public const int GuildVaultLogLines = 100;

    /// <summary>Most slots a vault can be configured with.</summary>
    public const int MaxGuildVaultSlots = 54;
}
