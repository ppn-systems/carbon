// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>The gathering time goes to what is missing, at the yield the props give.</summary>
public sealed class GatheringTests
{
    private const int Level = 100;

    private static readonly Lazy<BalanceContent> s_content = new(() => BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory));

    [Fact]
    public void Gather_OnlyStarfallMissing_SpendsTheWholeTimeOnIt()
    {
        Rig rig = new(s_content.Value);
        double[] missing = rig.Missing("starfall_ore", 1_000d);

        rig.Gathering.Gather(Level, lowestWornTier: 6, hours: 10d, missing);

        // 15 % of 10 h is 1.5 h; 2 veins an hour of 2 ore each is 4 ore an hour.
        rig.Held("starfall_ore").Should().Be(6L);
        rig.Field.Veins.Where(v => v.Ore != "starfall_ore").Should().OnlyContain(v => rig.Held(v.Ore) == 0L);
    }

    [Fact]
    public void Gather_TheScarcestOreFirst_ThenTheNext()
    {
        Rig rig = new(s_content.Value);
        double[] missing = rig.Missing("starfall_ore", 2d);
        missing[rig.IndexOf("copper_ore")] = 1_000d;

        rig.Gathering.Gather(Level, lowestWornTier: 6, hours: 10d, missing);

        // 2 starfall take half an hour; the other hour goes to copper at 60 an hour.
        rig.Held("starfall_ore").Should().Be(2L);
        rig.Held("copper_ore").Should().Be(60L);
        rig.Held("iron_ore").Should().Be(0L);
    }

    [Fact]
    public void Gather_NothingMissing_SpreadsTheTimeOverEveryVeinWorthIt()
    {
        Rig rig = new(s_content.Value);

        rig.Gathering.Gather(Level, lowestWornTier: 1, hours: 80d, new double[rig.Field.Veins.Count]);

        // 12 h over 8 veins is 1.5 h each.
        rig.Held("starfall_ore").Should().Be(6L);
        rig.Held("copper_ore").Should().Be(90L);
        rig.Held("plant_fiber").Should().Be(135L);
    }

    [Fact]
    public void Veins_AnEditedYield_IsWhatTheRunGathers()
    {
        BalanceContent edited = EditedConfig.Load("props.json", json =>
        {
            json["harvest"]!["starfallVein"]!["quantity"] = 6;
            json["trees"]!["mature"]!["yield"] = 5;
        });

        VeinField field = new(edited, BalanceProfile.Fast);

        field.Veins.Single(v => v.Ore == "starfall_ore").PerHour.Should().Be(12d);
        field.Veins.Single(v => v.Ore == "wood_log").PerHour.Should().Be(100d);
        field.Veins.Single(v => v.Ore == "copper_ore").PerHour.Should().Be(60d);
    }

    private sealed class Rig
    {
        private readonly BalanceContent _content;
        private readonly CharacterState _state;

        public Rig(BalanceContent content)
        {
            _content = content;
            ProgressionSimulator simulator = new(content, BalanceProfile.Fast);
            _state = simulator.State;
            this.Field = new VeinField(content, BalanceProfile.Fast);
            this.Gathering = new Gathering(BalanceProfile.Fast, content.Economy, simulator.Ladder, _state, this.Field);
        }

        public VeinField Field { get; }

        public Gathering Gathering { get; }

        public int IndexOf(string ore) => this.Field.Veins.ToList().FindIndex(v => v.Ore == ore);

        public double[] Missing(string ore, double units)
        {
            double[] missing = new double[this.Field.Veins.Count];
            missing[this.IndexOf(ore)] = units;
            return missing;
        }

        public long Held(string ore) => _state.Stock.Count(_content.Economy.Items.ResolveId(ore));
    }
}
