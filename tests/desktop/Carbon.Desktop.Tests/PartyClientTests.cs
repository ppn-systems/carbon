// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Parties;
using Carbon.Contracts.Social.Parties.S2C;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Elements.Bars;
using Carbon.Desktop.Hud.Social.Party;
using Carbon.Desktop.Networking.Social;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>ADR-101 on the client: the roster and vitals, the chat commands and the frame's place at 1280x720.</summary>
public sealed class PartyClientTests
{
    private static PartySession Session(params string[] names)
    {
        PartySession session = new(Outbox.Offline);
        Roster(session, names, new bool[names.Length]);
        return session;
    }

    private static void Roster(PartySession session, string[] names, bool[] online)
    {
        using PartyChangedEvent status = new()
        {
            Members = [.. names.Zip(online, static (name, isOnline) => new PartyMemberWire { Name = name, IsOnline = isOnline })],
            LeaderIndex = 0,
            SelfIndex = 0,
        };
        session.OnStatus(status);
    }

    [Fact]
    public void Vitals_FillTheirMember_AndARosterChangeKeepsThem()
    {
        PartySession session = Session("An", "Binh", "Chi");
        using PartyVitalsChangedEvent vitals = new() { Slot = 2, Health = 7, MaxHealth = 10, WorldId = "overworld" };
        session.OnVitals(vitals);

        Roster(session, ["An", "Chi"], [true, true]);

        session.Current!.Members[1].Health.Should().Be(7);
        session.Current.Members[1].WorldId.Should().Be("overworld");
    }

    [Fact]
    public void EmptyOrMalformedRoster_MeansNoParty()
    {
        PartySession session = Session("An", "Binh");

        Roster(session, ["An"], []);
        session.Current.Should().BeNull();
        using PartyVitalsChangedEvent vitals = new() { Slot = 0 };
        session.OnVitals(vitals);
        session.Current.Should().BeNull();
    }

    [Theory]
    [InlineData("/invite Binh", ChatCommandKind.PartyInvite, "Binh")]
    [InlineData("/pkick Binh", ChatCommandKind.PartyKick, "Binh")]
    [InlineData("/plead Binh", ChatCommandKind.PartyPromote, "Binh")]
    [InlineData("/pleave", ChatCommandKind.PartyLeave, "")]
    [InlineData("/pdisband", ChatCommandKind.PartyDisband, "")]
    public void PartyCommands_Parse(string input, ChatCommandKind kind, string target)
    {
        ChatCommand command = ChatCommand.Parse(input, ChatChannel.Nearby, null);

        command.Kind.Should().Be(kind);
        command.TargetName.Should().Be(target);
    }

    [Fact]
    public void SlashP_SendsOnThePartyChannel()
    {
        ChatCommand command = ChatCommand.Parse("/p xin chào", ChatChannel.Nearby, null);

        command.Channel.Should().Be(ChatChannel.Party);
        command.Text.Should().Be("xin chào");
    }

    [Fact]
    public void Frame_WithFiveMembers_EndsAboveTheChatAt720()
    {
        PartyView party = Session("An", "Binh", "Chi", "Dung", "Em").Current!;

        HudLeftColumn column = new();
        column.Arrange(Carbon.Desktop.Hud.Chat.ChatPanelLayout.GetPanelRect(1280, 720).Y, targets: 0, party.Members.Count, pet: false);

        RectangleF frame = PartyFrameWidget.Rect(party, column.Party);

        frame.Bottom.Should().BeLessThanOrEqualTo(Carbon.Desktop.Hud.Chat.ChatPanelLayout.GetPanelRect(1280, 720).Y);
        frame.Right.Should().BeLessThan(HudColumnLayout.GetMinimapFrameRect(1280).X);
    }

    [Fact]
    public void TargetInviteBit_IsForTheLeaderWithAFreeSeat()
    {
        PlayerTargetElement.PartyActionBit(null, "Chi").Should().NotBe(0);
        PlayerTargetElement.PartyActionBit(Session("An", "Binh").Current, "Chi").Should().NotBe(0);
        PlayerTargetElement.PartyActionBit(Session("An", "Binh").Current, "Binh").Should().Be(0);
        PlayerTargetElement.PartyActionBit(Session("An", "B", "C", "D", "E").Current, "Chi").Should().Be(0);
    }
}
