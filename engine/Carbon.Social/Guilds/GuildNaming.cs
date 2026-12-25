// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;

namespace Carbon.Social.Guilds;

/// <summary>
/// How long a guild name and tag may be (ADR-060). Which characters they may hold and the masked words are the server's
/// to check.
/// </summary>
public static class GuildNaming
{
    /// <summary>Gets whether a cleaned name of this many UTF-16 code units is long enough and not too long.</summary>
    public static bool IsNameLength(int length) => length is >= SocialLimits.MinGuildNameLength and <= SocialLimits.MaxGuildNameLength;

    /// <summary>Gets whether a trimmed tag of this many characters is long enough and not too long.</summary>
    public static bool IsTagLength(int length) => length is >= SocialLimits.MinGuildTagLength and <= SocialLimits.MaxGuildTagLength;
}
