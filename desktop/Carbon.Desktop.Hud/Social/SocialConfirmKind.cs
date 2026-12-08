// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Social;

/// <summary>Destructive or irreversible action requiring confirmation inside the Social modal (ADR-066).</summary>
public enum SocialConfirmKind : byte
{
    /// <summary>No confirmation modal open.</summary>
    None = 0,

    /// <summary>Confirm removing a friend.</summary>
    RemoveFriend = 1,

    /// <summary>Confirm kicking a guild member.</summary>
    KickMember = 2,

    /// <summary>Confirm transferring guild leadership.</summary>
    TransferLeader = 3,

    /// <summary>Confirm leaving the current guild.</summary>
    LeaveGuild = 4,

    /// <summary>Confirm disbanding the guild.</summary>
    DisbandGuild = 5,
}
