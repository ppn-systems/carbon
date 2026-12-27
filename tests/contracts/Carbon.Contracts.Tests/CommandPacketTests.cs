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
    public void CommandExecute_RoundTrip_KeepsText()
    {
        using CommandExecute cmd = new() { Text = "/give Player1 iron_sword 1" };
        using CommandExecute copy = CommandExecute.Deserialize(cmd.Serialize());

        Assert.Equal("/give Player1 iron_sword 1", copy.Text);
    }

    [Fact]
    public void CommandTreeSync_RoundTrip_KeepsEntries()
    {
        using CommandTreeSync tree = new()
        {
            Entries = ["help|?|[command|page]", "tp||<x> <y> | <player> [target]"],
        };
        using CommandTreeSync copy = CommandTreeSync.Deserialize(tree.Serialize());

        Assert.Equal(tree.Entries, copy.Entries);
    }

    [Fact]
    public void CommandFeedback_RoundTrip_KeepsCodeErrorArgsAndTick()
    {
        using CommandFeedback feedback = new()
        {
            Code = CommandFeedbackCode.Teleported,
            IsError = false,
            Args = ["Hero", "skyhaven", "0", "41"],
            ServerTick = 42_000UL,
        };
        using CommandFeedback copy = CommandFeedback.Deserialize(feedback.Serialize());

        Assert.Equal(CommandFeedbackCode.Teleported, copy.Code);
        Assert.False(copy.IsError);
        Assert.Equal(["Hero", "skyhaven", "0", "41"], copy.Args);
        Assert.Equal(42_000UL, copy.ServerTick);
    }

    [Fact]
    public void WorldEnvironmentSync_RoundTrip_KeepsTimeAndWeather()
    {
        using WorldEnvironmentSync env = new()
        {
            TimeOffsetTicks = -3600L,
            IsTimeFrozen = true,
            FrozenHour = 18.5f,
            Weather = WeatherKind.Thunder,
            RainIntensity = 0.95f,
            ServerTick = 123_456UL,
            ActiveNightEvent = NightEventKind.BloodMoon,
            NightEventPhase = NightEventPhase.Warning,
            MoonPhaseOverride = WorldEnvironmentSync.EncodeMoonPhaseOverride(MoonPhase.NewMoon),
            ScheduleRains = true,
        };
        using WorldEnvironmentSync copy = WorldEnvironmentSync.Deserialize(env.Serialize());

        Assert.Equal(-3600L, copy.TimeOffsetTicks);
        Assert.True(copy.IsTimeFrozen);
        Assert.Equal(18.5f, copy.FrozenHour);
        Assert.Equal(WeatherKind.Thunder, copy.Weather);
        Assert.Equal(0.95f, copy.RainIntensity);
        Assert.Equal(123_456UL, copy.ServerTick);
        Assert.Equal(NightEventKind.BloodMoon, copy.ActiveNightEvent);
        Assert.Equal(NightEventPhase.Warning, copy.NightEventPhase);
        Assert.Equal(WorldEnvironmentSync.EncodeMoonPhaseOverride(MoonPhase.NewMoon), copy.MoonPhaseOverride);
        Assert.True(copy.ScheduleRains);
        Assert.True(WorldEnvironmentSync.TryDecodeMoonPhaseOverride(copy.MoonPhaseOverride, out MoonPhase decoded));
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
