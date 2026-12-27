// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social;
using Carbon.Application.Parties;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Parties;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-101: what a party says, and in which order, over an invitation, a relog and a leave.</summary>
public sealed class PartyMessageOrderTests
{
    private const ulong An = 1UL;
    private const ulong Binh = 2UL;

    private static readonly Guid s_anId = Guid.NewGuid();
    private static readonly Guid s_binhId = Guid.NewGuid();

    [Fact]
    public void Invite_Accept_Relog_Leave_SayEverythingInOrder()
    {
        Recorder said = new();
        PartyParts parties = new(new PartyRules(), said, said, static _ => "skyhaven");
        parties.Presence.OnPlayerEntered(An, s_anId, "An", 101UL);
        parties.Presence.OnPlayerEntered(Binh, s_binhId, "Binh", 102UL);
        said.Log.Should().Equal("status 1 [] leader 0 you 0", "status 2 [] leader 0 you 0");

        said.Log.Clear();
        parties.Service.Command(An, PartyAction.Invite, "binh");
        said.Log.Should().Equal("offer 2 PartyInvite [An]");

        said.Log.Clear();
        said.Answer!(true);
        said.Log.Should().Equal(
            "notice 1 PartyJoined [Binh]",
            "notice 2 PartyJoined [Binh]",
            "status 1 [An+,Binh+] leader 0 you 0",
            "status 2 [An+,Binh+] leader 0 you 1");

        said.Log.Clear();
        parties.Presence.OnPlayerLeft(Binh);
        parties.Presence.OnPlayerEntered(3UL, s_binhId, "Binh", 103UL);
        said.Log.Should().Equal(
            "status 1 [An+,Binh-] leader 0 you 0",
            "status 1 [An+,Binh+] leader 0 you 0",
            "status 3 [An+,Binh+] leader 0 you 1");

        said.Log.Clear();
        parties.Service.Command(An, PartyAction.Leave, null);
        said.Log.Should().Equal(
            "notice 1 PartyLeft [An]",
            "notice 3 PartyLeft [An]",
            "status 1 [] leader 0 you 0",
            "notice 3 PartyDisbanded []",
            "status 3 [] leader 0 you 0");
    }

    private sealed class Recorder : IPartyOutboundSink, ISystemNoticeService
    {
        public List<string> Log { get; } = [];

        public Action<bool>? Answer { get; private set; }

        public void Notify(ulong connectionId, SystemNoticeKind kind, params string[] args) =>
            this.Log.Add($"notice {connectionId} {kind} [{string.Join(',', args)}]");

        public void Announce(string text) => throw new NotSupportedException();

        public uint Offer(ulong connectionId, SystemNoticeKind kind, TimeSpan lifetime, Action<bool> onAnswer, params string[] args)
        {
            this.Answer = onAnswer;
            this.Log.Add($"offer {connectionId} {kind} [{string.Join(',', args)}]");
            return 1U;
        }

        public void SendPartyChangedEvent(ulong connectionId, PartyStatusView view)
        {
            string[] names = new string[view.Names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = view.Names[i] + (view.Online[i] ? "+" : "-");
            }

            this.Log.Add($"status {connectionId} [{string.Join(',', names)}] leader {view.LeaderIndex} you {view.SelfIndex}");
        }

        public void SendPartyPingedEvent(ReadOnlySpan<ulong> recipientConnectionIds, string senderName, int tileX, int tileY, PartyPingKind kind) =>
            throw new NotSupportedException();

        public void SendPartyVitalsChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, byte slot, in PartyVitalsSnapshot vitals) =>
            throw new NotSupportedException();
    }
}
