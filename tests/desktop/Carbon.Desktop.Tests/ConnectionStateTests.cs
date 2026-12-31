// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Desktop.Abstractions.Connection;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Connection.Transport;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The connection's state: what each event does in each state, and what the frame is asked to do when.</summary>
public sealed class ConnectionStateTests
{
    private readonly ManualClock _clock = new();

    // Each row names an event and the states it changes; in every other state it returns false and changes nothing.
    [Theory]
    [InlineData("Connecting", "Offline>Connecting Connecting>Connecting Linked>Connecting SignedIn>Connecting InWorld>Connecting " +
        "Lost>Connecting Waiting>Connecting Reconnecting>Connecting Dismissed>Connecting GivenUp>Connecting")]
    [InlineData("Linked", "Connecting>Linked Reconnecting>Reconnecting")]
    [InlineData("ConnectFailed", "Connecting>Offline")]
    [InlineData("SignedIn", "Linked>SignedIn")]
    [InlineData("EnteredWorld", "SignedIn>InWorld InWorld>InWorld")]
    [InlineData("Rejoined", "Reconnecting>InWorld")]
    [InlineData("LinkLost", "InWorld>Lost Linked>Offline SignedIn>Offline")]
    [InlineData("GiveUp", "Reconnecting>GivenUp")]
    [InlineData("ReconnectEnded", "Reconnecting>Waiting")]
    [InlineData("Dismiss", "Offline>Dismissed Connecting>Dismissed Linked>Dismissed SignedIn>Dismissed InWorld>Dismissed " +
        "Lost>Dismissed Waiting>Dismissed Reconnecting>Dismissed GivenUp>Dismissed")]
    [InlineData("SignOut", "SignedIn>Linked InWorld>Linked Lost>Offline Waiting>Offline Reconnecting>Offline")]
    [InlineData("ShutDown", "Offline>ShutDown Connecting>ShutDown Linked>ShutDown SignedIn>ShutDown InWorld>ShutDown " +
        "Lost>ShutDown Waiting>ShutDown Reconnecting>ShutDown Dismissed>ShutDown GivenUp>ShutDown")]
    [InlineData("LinksCut", "SignedIn>Waiting InWorld>Waiting Lost>Waiting Waiting>Waiting")]
    [InlineData("DatagramBinding", "InWorld>InWorld")]
    public void Event_InEveryState_ChangesOnlyTheStatesItFits(string eventName, string rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        Dictionary<ConnectionPhase, ConnectionPhase> expected = rows.Split(' ')
            .Select(row => row.Split('>'))
            .ToDictionary(row => Enum.Parse<ConnectionPhase>(row[0]), row => Enum.Parse<ConnectionPhase>(row[1]));

        foreach (ConnectionPhase from in Enum.GetValues<ConnectionPhase>())
        {
            ConnectionState state = this.Reach(from);
            bool fits = expected.TryGetValue(from, out ConnectionPhase to);

            bool taken = Raise(state, eventName);

            taken.Should().Be(fits, "{0} in {1}", eventName, from);
            state.Phase.Should().Be(fits ? to : from, "{0} in {1}", eventName, from);
        }
    }

    [Theory]
    [InlineData("InWorld", "ReportLoss", "Waiting")]
    [InlineData("Lost", "ReportLoss", "Waiting")]
    [InlineData("Waiting", "Reconnect", "Reconnecting")]
    [InlineData("Offline", "None", "Offline")]
    [InlineData("Connecting", "None", "Connecting")]
    [InlineData("Linked", "None", "Linked")]
    [InlineData("SignedIn", "None", "SignedIn")]
    [InlineData("Reconnecting", "None", "Reconnecting")]
    [InlineData("Dismissed", "None", "Dismissed")]
    [InlineData("GivenUp", "None", "GivenUp")]
    [InlineData("ShutDown", "None", "ShutDown")]
    public void Due_WithTheLinkDown_AsksWhatThatStateNeeds(string from, string due, string to)
    {
        ConnectionState state = this.Reach(Enum.Parse<ConnectionPhase>(from));
        this.Pass(10);

        state.Due(linkUp: false, datagramUp: false, hasHero: true).Should().Be(Enum.Parse<ConnectionDue>(due));

        state.Phase.Should().Be(Enum.Parse<ConnectionPhase>(to));
    }

    [Fact]
    public void Due_WithNoCharacter_AsksNothingAndKeepsTheLossForLater()
    {
        ConnectionState state = this.Reach(ConnectionPhase.InWorld);

        state.Due(linkUp: false, datagramUp: false, hasHero: false).Should().Be(ConnectionDue.None);

        state.Phase.Should().Be(ConnectionPhase.Lost);
    }

    [Fact]
    public void Reconnect_RefusedAfterTheNewLinkOpened_ReportsOneLossAndKeepsGrowingTheWaits()
    {
        ConnectionState state = this.Reach(ConnectionPhase.InWorld);
        int losses = 0;
        List<double> tries = [];
        double seconds = 0;

        // Frames of a tenth of a second; each try opens a link, lives for two frames and is refused.
        int framesInFlight = 0;
        while (tries.Count < 4)
        {
            bool attempting = state.Phase == ConnectionPhase.Reconnecting;
            ConnectionDue due = state.Due(linkUp: attempting, datagramUp: false, hasHero: true);
            losses += (due & ConnectionDue.ReportLoss) != 0 ? 1 : 0;
            (due & ConnectionDue.BindDatagram).Should().Be(ConnectionDue.None, "no UDP before the hero is back");
            if ((due & ConnectionDue.Reconnect) != 0)
            {
                tries.Add(Math.Round(seconds, 1));
                state.Linked().Should().BeTrue();
                state.IsSignedIn.Should().BeFalse("a new link is never signed in");
                framesInFlight = 2;
            }
            else if (attempting && --framesInFlight == 0)
            {
                state.ReconnectEnded();
            }

            this.Pass(0.1);
            seconds += 0.1;
        }

        losses.Should().Be(1);
        double[] gaps = [.. tries.Zip(tries.Skip(1), (a, b) => Math.Round(b - a, 1))];
        gaps.Should().Equal(1.7, 3.2, 5.2);
    }

    [Fact]
    public void Connecting_FromInWorld_TheNewLinkIsNotSignedIn()
    {
        ConnectionState state = this.Reach(ConnectionPhase.InWorld);

        state.Connecting();
        state.Linked();

        state.IsSignedIn.Should().BeFalse();
    }

    [Theory]
    [InlineData("Dismiss", "Dismissed")]
    [InlineData("ShutDown", "ShutDown")]
    public void Event_WhileAReconnectRuns_StandsAfterItEnds(string eventName, string stays)
    {
        ConnectionState state = this.Reach(ConnectionPhase.Reconnecting);

        Raise(state, eventName);

        state.Rejoined().Should().BeFalse("the hero is not this connection's to bring back");
        state.ReconnectEnded().Should().BeTrue();
        state.Phase.Should().Be(Enum.Parse<ConnectionPhase>(stays));
        this.Pass(100);
        state.Due(linkUp: false, datagramUp: false, hasHero: true).Should().Be(ConnectionDue.None);
    }

    [Fact]
    public void ReconnectEnded_TheNextTryWaitsFromTheEndOfTheLast()
    {
        ConnectionState state = this.Reach(ConnectionPhase.Reconnecting);
        this.Pass(20);

        state.ReconnectEnded();

        this.Pass(1.4);
        state.Due(false, false, true).Should().Be(ConnectionDue.None);
        this.Pass(0.1);
        state.Due(false, false, true).Should().Be(ConnectionDue.Reconnect);
    }

    [Fact]
    public void Datagram_FailedBinds_WaitOnePointFiveThreeSixAndEightSecondsFromTheirEnd()
    {
        ConnectionState state = this.Reach(ConnectionPhase.InWorld);
        double[] waits = [1.5, 1.5, 3, 6, 8, 8];

        foreach (double wait in waits)
        {
            this.Pass(wait - 0.1);
            state.Due(true, false, true).Should().Be(ConnectionDue.None, "the bind waits {0} s", wait);
            this.Pass(0.1);
            state.Due(true, false, true).Should().Be(ConnectionDue.BindDatagram);
            this.Pass(5);
            state.Due(true, false, true).Should().Be(ConnectionDue.None, "one bind at a time");
            state.Datagrams.BindEnded(bound: false).Should().BeTrue();
            state.Datagrams.Phase.Should().Be(DatagramPhase.Waiting);
        }
    }

    [Fact]
    public void Datagram_LostAfterBeingUp_IsBoundAtOnce_AndAFailedSendWaits()
    {
        ConnectionState state = this.Reach(ConnectionPhase.InWorld);
        state.Due(true, true, true);
        state.Datagrams.Phase.Should().Be(DatagramPhase.Bound);

        state.Due(true, false, true).Should().Be(ConnectionDue.BindDatagram);
        state.Datagrams.Faulted().Should().BeFalse("the bind that runs replaces the link that failed");
        state.Datagrams.BindEnded(bound: true);
        state.Due(true, true, true);

        state.Datagrams.Faulted().Should().BeTrue();
        state.Due(true, false, true).Should().Be(ConnectionDue.None);
        this.Pass(1.5);
        state.Due(true, false, true).Should().Be(ConnectionDue.BindDatagram);
    }

    [Fact]
    public void Datagram_Cut_IsBoundAfterTheGivenWait()
    {
        ConnectionState state = this.Reach(ConnectionPhase.InWorld);
        state.Due(true, true, true);

        state.Datagrams.Cut(TimeSpan.FromSeconds(2));

        state.Due(true, false, true).Should().Be(ConnectionDue.None);
        this.Pass(2);
        state.Due(true, false, true).Should().Be(ConnectionDue.BindDatagram);
    }

    private static bool Raise(ConnectionState state, string eventName) => eventName switch
    {
        "Connecting" => state.Connecting(),
        "Linked" => state.Linked(),
        "ConnectFailed" => state.ConnectFailed(),
        "SignedIn" => state.SignedIn(),
        "EnteredWorld" => state.EnteredWorld(),
        "Rejoined" => state.Rejoined(),
        "LinkLost" => state.LinkLost(),
        "GiveUp" => state.GiveUp(),
        "ReconnectEnded" => state.ReconnectEnded(),
        "Dismiss" => state.Dismiss(SessionLinkState.PlayedElsewhere),
        "SignOut" => state.SignOut(),
        "ShutDown" => state.ShutDown(),
        "LinksCut" => state.LinksCut(TimeSpan.FromSeconds(1)),
        "DatagramBinding" => state.DatagramBinding(),
        _ => throw new ArgumentOutOfRangeException(nameof(eventName), eventName, null),
    };

    private void Pass(double seconds) => _clock.Advance(TimeSpan.FromSeconds(seconds));

    // A state in the phase named, reached the way the client reaches it.
    private ConnectionState Reach(ConnectionPhase phase)
    {
        ConnectionState state = new(_clock);
        if (phase == ConnectionPhase.Offline)
        {
            return state;
        }

        state.Connecting();
        if (phase >= ConnectionPhase.Linked)
        {
            state.Linked();
        }

        if (phase is ConnectionPhase.SignedIn or >= ConnectionPhase.InWorld)
        {
            state.SignedIn();
        }

        if (phase >= ConnectionPhase.InWorld)
        {
            state.EnteredWorld();
        }

        if (phase is ConnectionPhase.Lost or ConnectionPhase.Waiting or ConnectionPhase.Reconnecting or ConnectionPhase.GivenUp)
        {
            state.LinkLost();
        }

        if (phase is ConnectionPhase.Waiting or ConnectionPhase.Reconnecting or ConnectionPhase.GivenUp)
        {
            state.Due(false, false, true);
        }

        if (phase is ConnectionPhase.Reconnecting or ConnectionPhase.GivenUp)
        {
            this.Pass(1);
            state.Due(false, false, true);
        }

        if (phase == ConnectionPhase.GivenUp)
        {
            state.GiveUp();
            state.ReconnectEnded();
        }

        if (phase == ConnectionPhase.Dismissed)
        {
            state.Dismiss(SessionLinkState.PlayedElsewhere);
        }

        if (phase == ConnectionPhase.ShutDown)
        {
            state.ShutDown();
        }

        state.Phase.Should().Be(phase);
        return state;
    }
}
