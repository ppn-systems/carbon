// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Hud.Social;

/// <summary>An entry of the Social panel's name menu (ADR-060).</summary>
public enum SocialMenuAction : byte
{
    /// <summary>Start a whisper.</summary>
    Whisper = 0,

    /// <summary>Invite to the guild.</summary>
    InviteToGuild = 1,

    /// <summary>Remove from the friend list.</summary>
    RemoveFriend = 2,

    /// <summary>Make an officer.</summary>
    Promote = 3,

    /// <summary>Make a member.</summary>
    Demote = 4,

    /// <summary>Hand over the lead.</summary>
    MakeLeader = 5,

    /// <summary>Remove from the guild.</summary>
    Kick = 6,
}
