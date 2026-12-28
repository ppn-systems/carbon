// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Common.Sidecar;
using FluentAssertions;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>The lines about the door of a local world, both ways (ADR-203 D1, D7).</summary>
public sealed class SidecarLanLineTests
{
    [Theory]
    [InlineData(false, "", "CARBON_LAN closed")]
    [InlineData(true, "", "CARBON_LAN open")]
    [InlineData(true, "an,binh", "CARBON_LAN open an,binh")]
    public void Status_IsReadAsWritten(bool open, string names, string line)
    {
        ArgumentNullException.ThrowIfNull(names);
        string[] guests = names.Length == 0 ? [] : names.Split(',');

        SidecarLanStatus.Format(open, guests).Should().Be(line);
        SidecarLanStatus.TryParse(line, out bool readOpen, out IReadOnlyList<string> readGuests).Should().BeTrue();
        readOpen.Should().Be(open);
        readGuests.Should().Equal(guests);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("CARBON_LAN")]
    [InlineData("CARBON_LAN ajar")]
    [InlineData("info: CARBON_LAN open")]
    public void Status_OfAnyOtherLine_IsNone(string? line) =>
        SidecarLanStatus.TryParse(line, out _, out _).Should().BeFalse();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheDoorCommand_IsReadAsWritten(bool open)
    {
        SidecarControlCommand.TryParseLan(SidecarControlCommand.FormatLan(open), out bool read).Should().BeTrue();

        read.Should().Be(open);
    }

    [Theory]
    [InlineData("LAN 2")]
    [InlineData("LAN")]
    [InlineData("PAUSE 1")]
    public void TheDoorCommand_OfAnyOtherLine_IsNone(string line) =>
        SidecarControlCommand.TryParseLan(line, out _).Should().BeFalse();

    [Fact]
    public void TheSendOutCommand_CarriesTheName()
    {
        SidecarControlCommand.TryParseSendOut(SidecarControlCommand.FormatSendOut("binh"), out string name).Should().BeTrue();

        name.Should().Be("binh");
    }

    [Theory]
    [InlineData("SENDOUT")]
    [InlineData("SENDOUT ")]
    [InlineData("LAN 1")]
    public void TheSendOutCommand_WithoutAName_IsNone(string line) =>
        SidecarControlCommand.TryParseSendOut(line, out _).Should().BeFalse();
}
