// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Sidecar;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Maps.Environment;
using Carbon.Contracts.Maps.Environment.S2C;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Commands.C2S;
using Carbon.Contracts.Social.Commands.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contracts of slash commands, RBAC tree sync, and world environment sync (ADR-065).</summary>
public sealed class CommandPacketTests
{
    [Fact]
    public void RunCommandLine_RoundTrip_KeepsText()
    {
        using RunCommandLine cmd = new() { Text = "/give Player1 iron_sword 1" };
        using RunCommandLine copy = RunCommandLine.Deserialize(cmd.Serialize());

        Assert.Equal("/give Player1 iron_sword 1", copy.Text);
    }

    [Fact]
    public void CommandTreeChangedEvent_RoundTrip_KeepsEntries()
    {
        using CommandTreeChangedEvent tree = new()
        {
            Entries = ["help|?|[command|page]", "tp||<x> <y> | <player> [target]"],
        };
        using CommandTreeChangedEvent copy = CommandTreeChangedEvent.Deserialize(tree.Serialize());

        Assert.Equal(tree.Entries, copy.Entries);
    }

    [Fact]
    public void CommandFeedbackEvent_RoundTrip_KeepsCodeErrorArgsAndTick()
    {
        using CommandFeedbackEvent feedback = new()
        {
            Code = CommandFeedbackCode.Teleported,
            IsError = false,
            Args = ["Hero", "skyhaven", "0", "41"],
        };
        using CommandFeedbackEvent copy = CommandFeedbackEvent.Deserialize(feedback.Serialize());

        Assert.Equal(CommandFeedbackCode.Teleported, copy.Code);
        Assert.False(copy.IsError);
        Assert.Equal(["Hero", "skyhaven", "0", "41"], copy.Args);
    }

    [Fact]
    public void WorldEnvironmentChangedEvent_RoundTrip_KeepsTimeAndWeather()
    {
        using WorldEnvironmentChangedEvent env = new()
        {
            TimeOffsetTicks = -3600L,
            IsTimeFrozen = true,
            FrozenHour = 18.5f,
            Weather = WeatherKind.Thunder,
            RainIntensity = 0.95f,
            ServerTick = 123_456UL,
            ActiveNightEvent = NightEventKind.BloodMoon,
            NightEventPhase = NightEventPhase.Warning,
            HasMoonPhaseOverride = true,
            MoonPhaseOverride = MoonPhase.NewMoon,
            ScheduleRains = true,
        };
        using WorldEnvironmentChangedEvent copy = WorldEnvironmentChangedEvent.Deserialize(env.Serialize());

        Assert.Equal(-3600L, copy.TimeOffsetTicks);
        Assert.True(copy.IsTimeFrozen);
        Assert.Equal(18.5f, copy.FrozenHour);
        Assert.Equal(WeatherKind.Thunder, copy.Weather);
        Assert.Equal(0.95f, copy.RainIntensity);
        Assert.Equal(123_456UL, copy.ServerTick);
        Assert.Equal(NightEventKind.BloodMoon, copy.ActiveNightEvent);
        Assert.Equal(NightEventPhase.Warning, copy.NightEventPhase);
        Assert.True(copy.HasMoonPhaseOverride);
        Assert.Equal(MoonPhase.NewMoon, copy.MoonPhaseOverride);
        Assert.True(copy.ScheduleRains);
        Assert.True(WorldEnvironmentChangedEvent.TryDecodeMoonPhaseOverride(
            WorldEnvironmentChangedEvent.EncodeMoonPhaseOverride(MoonPhase.NewMoon), out MoonPhase decoded));
        Assert.Equal(MoonPhase.NewMoon, decoded);
    }

    [Fact]
    public void WireProtocol_Version_IsAtLeastOne() => Assert.True(WireProtocol.Version >= 1);

    [Fact]
    public void SidecarControlCommand_FormatAndTryParse_RoundTripsAndRejectsNoise()
    {
        Assert.Equal("CHEATS 1", SidecarControlCommand.FormatCheats(true));
        Assert.Equal("CHEATS 0", SidecarControlCommand.FormatCheats(false));

        Assert.True(SidecarControlCommand.TryParseCheats(" cheats 1 ", out bool on));
        Assert.True(on);

        Assert.True(SidecarControlCommand.TryParseCheats("CHEATS 0", out bool off));
        Assert.False(off);

        Assert.False(SidecarControlCommand.TryParseCheats(null, out _));
        Assert.False(SidecarControlCommand.TryParseCheats("STOP", out _));
    }

    [Fact]
    public void SidecarControlCommand_Pause_IsOneLineWithOneOrNought()
    {
        Assert.Equal("PAUSE 1", SidecarControlCommand.FormatPause(true));
        Assert.Equal("PAUSE 0", SidecarControlCommand.FormatPause(false));

        Assert.True(SidecarControlCommand.TryParsePause(" pause 1 ", out bool on));
        Assert.True(on);

        Assert.True(SidecarControlCommand.TryParsePause("PAUSE 0", out bool off));
        Assert.False(off);

        Assert.False(SidecarControlCommand.TryParsePause(null, out _));
        Assert.False(SidecarControlCommand.TryParsePause("CHEATS 1", out _));
    }

    [Fact]
    public void CommandTreeWireCodec_EncodeAndDecode_PreservesNameAliasesAndShape()
    {
        CommandShape shape = new([new CommandForm(
        [
            new CommandArgument("x", false, CommandArgumentKind.Coordinate, []),
            new CommandArgument("y", true, CommandArgumentKind.Coordinate, []),
        ])]);
        string wire = CommandTreeWireCodec.Encode("teleport", ["tp"], shape);
        Assert.Equal("teleport|tp|=<x:$coordinate> [y:$coordinate]", wire);

        Assert.True(CommandTreeWireCodec.TryDecode(
            " TP | tele,move |=<x:$coordinate>", out string name, out string[] aliases, out CommandShape? read, out _));
        Assert.Equal("tp", name);
        Assert.Equal(["tele", "move"], aliases);
        Assert.Equal("x", Assert.Single(Assert.Single(read!.Forms).Arguments).Name);

        Assert.False(CommandTreeWireCodec.TryDecode("   ", out _, out _, out _, out _));
        Assert.False(CommandTreeWireCodec.TryDecode("|alias|syntax", out _, out _, out _, out _));
    }
}
