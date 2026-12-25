// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;

namespace Carbon.Social.Guilds;

/// <summary>Whether one more application may be filed (ADR-066), and which refusal comes first.</summary>
public static class GuildApplicationRules
{
    /// <summary>Judges one application.</summary>
    /// <param name="alreadyApplied">Whether the player has an open application to this guild.</param>
    /// <param name="openOfPlayer">Open applications of the player, to any guild.</param>
    /// <param name="openToGuild">Open applications to the guild, of any player.</param>
    public static GuildApplicationRefusal Judge(bool alreadyApplied, int openOfPlayer, int openToGuild) =>
        alreadyApplied ? GuildApplicationRefusal.AlreadyApplied
            : openOfPlayer >= SocialLimits.MaxPendingApplicationsPerPlayer ? GuildApplicationRefusal.PlayerLimit
            : openToGuild >= SocialLimits.MaxGuildApplicationsPerGuild ? GuildApplicationRefusal.GuildLimit
            : GuildApplicationRefusal.None;
}
