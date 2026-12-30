// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Net;
using Carbon.Desktop.Abstractions.Singleplayer.Lan;
using Carbon.Desktop.Networking.Singleplayer;
using Carbon.Primitives.Net;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The door of a local world as the client knows it, and the addresses it shows for it (ADR-203 D1, D6).</summary>
public sealed class LanDoorViewTests
{
    private int _reads;

    [Fact]
    public void TheView_FollowsWhatTheHostWrites_NotWhatWasAsked()
    {
        LanDoorView view = this.NewView();
        view.Reset(57210);

        view.Asked(open: true);
        view.Status.State.Should().Be(LanDoorState.Opening);
        view.Status.Addresses.Should().BeEmpty();

        view.Read("CARBON_LAN open");
        view.Read("CARBON_LAN open binh");

        view.Status.State.Should().Be(LanDoorState.Open);
        view.Status.Guests.Should().Equal("binh");
        view.Status.Port.Should().Be(57210);
        view.Status.Addresses.Should().ContainSingle();
        _reads.Should().Be(1, "the addresses are read when the door opens");

        view.Asked(open: true);
        view.Status.State.Should().Be(LanDoorState.Open, "it is open already");

        view.Asked(open: false);
        view.Status.State.Should().Be(LanDoorState.Closing);
        view.Read("CARBON_LAN closed");
        view.Status.Should().Be(LanStatus.Closed);
    }

    [Fact]
    public void TheView_IsClosedForANewHost_AndReadsNothingElse()
    {
        LanDoorView view = this.NewView();
        view.Reset(57210);
        view.Read("CARBON_LAN open binh");

        view.Reset(57212);
        view.Read("info: a log line");

        view.Status.Should().Be(LanStatus.Closed);
    }

    [Fact]
    public void TheAddresses_AreTheOnesAGuestCouldReach_HomeNetworkFirst()
    {
        string[] own = ["127.0.0.1", "203.0.113.7", "169.254.3.4", "26.1.2.3", "192.168.1.20", "100.64.0.9", "25.4.5.6", "fe80::1"];

        LanAddressBook.Pick([.. own.Select(IPAddress.Parse)]).Should().Equal(
            new LanAddress(AddressOrigin.LocalNetwork, "192.168.1.20"),
            new LanAddress(AddressOrigin.Tailscale, "100.64.0.9"),
            new LanAddress(AddressOrigin.Radmin, "26.1.2.3"),
            new LanAddress(AddressOrigin.Hamachi, "25.4.5.6"));
    }

    private LanDoorView NewView() => new(() =>
    {
        _reads++;
        return [new LanAddress(AddressOrigin.LocalNetwork, "192.168.1.20")];
    });
}
