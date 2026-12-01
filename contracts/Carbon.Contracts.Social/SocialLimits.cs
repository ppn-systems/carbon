// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social;

/// <summary>Limits of friends and guilds (ADR-060), shared so the client shows what the server enforces.</summary>
public static class SocialLimits
{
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
}
