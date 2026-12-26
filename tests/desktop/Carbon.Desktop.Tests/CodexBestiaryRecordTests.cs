// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text;
using Carbon.Contracts.Items.S2C;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Networking.Codex;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What a click, Tab, the wheel and a drag do in the bestiary and the atlas, as before their parts were split (prompt 319).
/// Controls are found through Tab and named by what a press on them does, so the answers hold when a page moves them.
/// </summary>
public sealed class CodexBestiaryRecordTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly MultiplayerSession _world = new(new ServerOptions(), new PathOptions());
    private readonly CodexModalWidget _codex = new();

    public CodexBestiaryRecordTests()
    {
        _world.Feature<GameConfigSession>().Apply(ShippedConfig.Catalog("items", "food", "recipes", "enhancement", "repair", "monsters", "progression", "enchantments"));
        this.Discover();
    }

    public void Dispose() => _world.DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Theory]
    [InlineData(CodexModalTab.Bestiary, "tab:0 tab:1 tab:2 tab:3 filter:0 filter:1 filter:2 filter:3 monster+ place+ drop close")]
    [InlineData(CodexModalTab.Biomes, "tab:0 tab:1 tab:2 tab:3 biome+ monster+ close")]
    public void Tab_WalksThePage_InTheRecordedOrder(CodexModalTab tab, string recorded)
    {
        List<string> answers = [.. this.Stops(tab).Select(stop => this.Press(tab, stop))];

        Collapsed(answers).Should().Be(recorded);
    }

    [Theory]
    [InlineData(CodexModalTab.Bestiary)]
    [InlineData(CodexModalTab.Biomes)]
    public void Entries_ChooseTheirMonsters_InTheOrderOfTheConfig(CodexModalTab tab)
    {
        ushort[] chosen = [.. this.Stops(tab).Select(stop => this.Press(tab, stop))
            .Where(static a => a.StartsWith("monster:", StringComparison.Ordinal))
            .Select(static a => ushort.Parse(a["monster:".Length..], System.Globalization.CultureInfo.InvariantCulture))];
        ushort[] species = [.. this.World(tab)];

        chosen.Should().NotBeEmpty().And.Equal(species.Take(chosen.Length));
    }

    [Fact]
    public void Wheel_MovesTheList_AndChoosesNothing()
    {
        CodexModalState state = new() { ActiveTab = CodexModalTab.Bestiary };
        CodexModalLayout layout = CodexModalLayout.Compute(Width, Height);
        Vector2 left = WindowRecordStage.Middle(layout.LeftPane);

        _codex.HandleScroll(1, left, state, _world, Width, Height);

        (state.BestiaryScroll.First, state.SelectedMonsterArchetypeId, state.ActiveTab)
            .Should().Be((1, 0, CodexModalTab.Bestiary));
    }

    [Fact]
    public void Drag_OfTheListBar_ShowsTheEnd()
    {
        CodexModalState state = new() { ActiveTab = CodexModalTab.Bestiary };
        CodexModalLayout layout = CodexModalLayout.Compute(Width, Height);
        RectangleF track = new CodexBestiaryLayout(layout).Track;
        Vector2 top = new(track.X + (track.Width * 0.5f), track.Y + 2f);

        _ = _codex.HandleClick(top, state, _world, Width, Height);
        _codex.HandleDrag(new Vector2(top.X, track.Bottom + 100f), true, state, Width, Height);

        state.BestiaryScroll.First.Should().Be(state.BestiaryScroll.Max).And.BePositive();
    }

    [Fact]
    public void Clicks_OnNothing_ChangeNothing_AndOutsideClose()
    {
        CodexModalState state = new() { ActiveTab = CodexModalTab.Bestiary };
        CodexModalLayout layout = CodexModalLayout.Compute(Width, Height);

        _codex.HandleClick(new Vector2(layout.RightPane.X + 2f, layout.RightPane.Y + 2f), state, _world, Width, Height).Should().BeTrue();
        (state.ActiveTab, state.BestiaryFilter, state.SelectedMonsterArchetypeId).Should().Be((CodexModalTab.Bestiary, CodexBestiaryFilter.All, 0));
        _codex.HandleClick(new Vector2(2f, 2f), state, _world, Width, Height).Should().BeFalse();
    }

    private static string Collapsed(List<string> answers)
    {
        StringBuilder text = new();
        string previous = string.Empty;
        foreach (string answer in answers)
        {
            // A wall shows more entries than a list: only their order is recorded, as one word.
            string word = answer.StartsWith("monster:", StringComparison.Ordinal) ? "monster+"
                : answer.StartsWith("place:", StringComparison.Ordinal) ? "place+"
                : answer.StartsWith("biome:", StringComparison.Ordinal) ? "biome+"
                : answer;
            if (word != previous)
            {
                _ = text.Append(text.Length > 0 ? " " : string.Empty).Append(word);
                previous = word;
            }
        }

        return text.ToString();
    }

    private List<Vector2> Stops(CodexModalTab tab)
    {
        CodexModalState state = this.Fresh(tab);
        HudFocusTargets targets = new();
        _codex.CollectFocus(targets, state, _world, Width, Height);
        return [.. Enumerable.Range(0, targets.Count).Select(i => WindowRecordStage.Middle(targets[i]))];
    }

    private CodexModalState Fresh(CodexModalTab tab) => new()
    {
        ActiveTab = tab,
        SelectedBiomeIndex = this.MostPeopledBiome(),
    };

    // What a press on a stop does, told apart from the fresh page.
    private string Press(CodexModalTab tab, Vector2 at)
    {
        CodexModalState state = this.Fresh(tab);
        CodexModalLayout layout = CodexModalLayout.Compute(Width, Height);
        if (!_codex.HandleClick(at, state, _world, Width, Height))
        {
            return "close";
        }

        int picked = TabAt(layout, at);
        if (picked >= 0)
        {
            return $"tab:{picked}";
        }

        if (tab == CodexModalTab.Bestiary)
        {
            return state.ActiveTab == CodexModalTab.Biomes ? $"place:{state.SelectedBiomeIndex}"
                : state.ActiveTab == CodexModalTab.Compendium ? "drop"
                : state.SelectedMonsterArchetypeId != 0 && at.X < layout.LeftPane.Right && ChipAt(layout, at) < 0 ? $"monster:{state.SelectedMonsterArchetypeId}"
                : ChipAt(layout, at) >= 0 ? $"filter:{state.BestiaryFilter:D}" : "-";
        }

        return state.ActiveTab == CodexModalTab.Bestiary ? $"monster:{state.SelectedMonsterArchetypeId}" : $"biome:{state.SelectedBiomeIndex}";
    }

    private static int TabAt(in CodexModalLayout layout, Vector2 at)
    {
        for (int i = 0; i < CodexModalLayout.Tabs; i++)
        {
            if (layout.TabRect((CodexModalTab)i).Contains(at))
            {
                return i;
            }
        }

        return -1;
    }

    private static int ChipAt(in CodexModalLayout layout, Vector2 at)
    {
        for (int f = 0; f < CodexBestiaryLayout.Filters; f++)
        {
            if (new CodexBestiaryLayout(layout).FilterRect(f).Contains(at))
            {
                return f;
            }
        }

        return -1;
    }

    private IEnumerable<ushort> World(CodexModalTab tab)
    {
        MonsterDefinition[] all = _world.Monsters.Current.Definitions.ToArray();
        int biome = this.MostPeopledBiome();
        return all.Where(m => tab == CodexModalTab.Bestiary || m.PreferredBiomes.Any(b => (int)b == biome)).Select(static m => m.ArchetypeId);
    }

    private int MostPeopledBiome()
    {
        int[] count = new int[CodexBiomeNames.Count];
        foreach (MonsterDefinition monster in _world.Monsters.Current.Definitions)
        {
            foreach (int biome in monster.PreferredBiomes.Select(static b => (int)b).Distinct())
            {
                count[biome]++;
            }
        }

        return Array.IndexOf(count, count.Max());
    }

    // Every monster known in full with one drop, every biome entered and every item found.
    private void Discover()
    {
        CodexSession codex = (CodexSession)typeof(MultiplayerSession)
            .GetField("_codex", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_world)!;
        ushort[] species = [.. _world.Monsters.Current.Definitions.ToArray().Select(m => m.ArchetypeId)];
        ushort drop = (ushort)_world.Items.Rules.Recipes.All[0].Output.ItemId;
        using CodexStatusSync status = new()
        {
            DiscoveredBiomeMask = ushort.MaxValue,
            MonsterArchetypeIds = species,
            MonsterKillCounts = [.. species.Select(static _ => 100U)],
            DiscoveredItemIds = [.. _world.Items.Rules.ItemCatalog.All.ToArray().Select(i => (ushort)i.Id)],
            DropOwnerArchetypeIds = species,
            DropItemIds = [.. species.Select(_ => drop)],
        };
        codex.OnStatus(status);
    }
}
