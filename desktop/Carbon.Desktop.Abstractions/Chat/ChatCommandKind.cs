// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>What a typed chat input asks for (ADR-058).</summary>
public enum ChatCommandKind : byte
{
    /// <summary>Nothing for the chat panel to do: empty input, or a line another part reads (<see cref="BuildTrustCommand"/>).</summary>
    None = 0,

    /// <summary>Send <see cref="ChatCommand.Text"/> on <see cref="ChatCommand.Channel"/>.</summary>
    Send = 1,

    /// <summary>Switch the input channel (and whisper target) without sending.</summary>
    SwitchChannel = 2,

    /// <summary>Block <see cref="ChatCommand.TargetName"/>.</summary>
    Block = 3,

    /// <summary>Unblock <see cref="ChatCommand.TargetName"/>.</summary>
    Unblock = 4,

    /// <summary>An unknown command or a command missing its name.</summary>
    Invalid = 5,

    /// <summary>Send a friend request to <see cref="ChatCommand.TargetName"/> (<c>/friend</c>, ADR-060).</summary>
    Friend = 6,

    /// <summary>Remove <see cref="ChatCommand.TargetName"/> from the friend list (<c>/unfriend</c>, ADR-060).</summary>
    Unfriend = 7,

    /// <summary>Found a guild named <see cref="ChatCommand.TargetName"/> with the tag in <see cref="ChatCommand.Text"/> (<c>/gcreate</c>, ADR-060).</summary>
    GuildCreate = 8,

    /// <summary>Invite <see cref="ChatCommand.TargetName"/> to the guild (<c>/ginvite</c>, ADR-060).</summary>
    GuildInvite = 9,

    /// <summary>Leave the guild (<c>/gleave</c>, ADR-060).</summary>
    GuildLeave = 10,

    /// <summary>Execute an authoritative server slash command (<c>0x5006</c>, ADR-065).</summary>
    ServerCommand = 11,

    /// <summary>Challenge a nearby player to a duel (<c>/duel</c>, ADR-084).</summary>
    Duel = 12,

    /// <summary>Challenge another guild to a war (<c>/war TAG</c>, ADR-097).</summary>
    GuildWar = 13,

    /// <summary>Invite a player to the party (ADR-101).</summary>
    PartyInvite = 14,

    /// <summary>Remove a party member.</summary>
    PartyKick = 15,

    /// <summary>Hand the party to a member.</summary>
    PartyPromote = 16,

    /// <summary>Leave the party.</summary>
    PartyLeave = 17,

    /// <summary>End the party.</summary>
    PartyDisband = 18,
}
