// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Guilds.C2S;

namespace Carbon.Contracts.Social.Guilds;

/// <summary>What a <see cref="GuildCommand"/> asks for (ADR-060). Append only.</summary>
public enum GuildAction : byte
{
    /// <summary>No action.</summary>
    None = 0,

    /// <summary>Found a guild (name and tag; costs gold). The founder becomes its leader.</summary>
    Create = 1,

    /// <summary>Invite an online player; they answer Accept/Decline on a system line. Leader and officers.</summary>
    Invite = 2,

    /// <summary>Leave the guild. A leader must hand over the lead first unless they are the last member.</summary>
    Leave = 3,

    /// <summary>Remove a member of a lower rank.</summary>
    Kick = 4,

    /// <summary>Make a member an officer. Leader only.</summary>
    Promote = 5,

    /// <summary>Make an officer a member. Leader only.</summary>
    Demote = 6,

    /// <summary>Hand the lead to another member; the old leader becomes an officer. Leader only.</summary>
    TransferLeader = 7,

    /// <summary>Close the guild and remove every member. Leader only.</summary>
    Disband = 8,

    /// <summary>Update the guild notice / MOTD. Leader and officers (ADR-066).</summary>
    SetNotice = 9,

    /// <summary>Submit a join application to a guild identified by <c>GuildTag</c> (ADR-066).</summary>
    Apply = 10,

    /// <summary>Withdraw a pending join application identified by <c>GuildTag</c> (ADR-066).</summary>
    CancelApplication = 11,

    /// <summary>Approve a pending join application from <c>TargetName</c>. Leader and officers (ADR-066).</summary>
    AcceptApplication = 12,

    /// <summary>Decline a pending join application from <c>TargetName</c>. Leader and officers (ADR-066).</summary>
    DeclineApplication = 13,
}
