// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Chat;
using Carbon.Application.Parties;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Networking.Sinks.Social;

namespace Carbon.Runtime.Composition.Steps;

/// <summary>Builds the parties and gives the worlds their roster.</summary>
internal static class PartyStep
{
    /// <summary>Creates the parties.</summary>
    public static PartyParts Create(ServerWorlds worlds, ChatParts chat)
    {
        // ADR-101: parties live in memory and span every world; the directory steps them after the worlds.
        PartyParts party = new(
            new PartyRules(),
            new PartyOutboundSink(worlds.Wire.Sender),
            chat.Notices,
            connectionId => worlds.Directory.ResolveForConnection(connectionId).WorldId,
            chat.BlockLists);
        worlds.Shared.JoinParties(party.Roster, party.Heartbeat);
        return party;
    }
}
