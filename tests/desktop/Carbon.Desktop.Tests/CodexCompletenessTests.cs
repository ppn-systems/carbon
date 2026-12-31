// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Application.World.Codex;
using Carbon.Contracts.Adventures.Codex;
using Carbon.Contracts.Adventures.Codex.S2C;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Codex.Bestiary;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Networking.Activities;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Economy;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Every drop and every material of the shipped data can be reached on its page (prompt 240).</summary>
[Collection("GameText")]
public sealed class CodexCompletenessTests : IDisposable
{
    private const int Width = 1280;

    private readonly MultiplayerSession _world = new(new ServerOptions(), new PathOptions());
    private readonly CodexModalWidget _codex;
    private readonly ILocalizer _previous = GameText.Current;
    private readonly CodexCatalogMetadata _metadata = new();

    public CodexCompletenessTests()
    {
        _codex = new CodexModalWidget(_world, _world, _world.Codex, _world.Achievements);
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));
        _ = localizer.SetLanguage("en");
        GameText.Current = localizer;
        _world.Feature<GameConfigSession>().Apply(ShippedConfig.Catalog("items", "food", "recipes", "enhancement", "repair", "monsters", "progression", "enchantments"));
        GameEconomy shipped = GameEconomy.LoadFromDirectory(RepositoryPaths.ConfigDirectory);
        _metadata.Rebuild(_world.Monsters.Current, shipped.Loot, shipped.Items);
        this.Discover();
    }

    public void Dispose()
    {
        GameText.Current = _previous;
        _world.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Theory]
    [InlineData(720)]
    [InlineData(560)]
    public void Bestiary_EveryDrop_IsReachedOnItsMonstersPage(int height)
    {
        List<string> missing = [];
        foreach (MonsterDefinition monster in _world.Monsters.Current.Definitions.ToArray())
        {
            ushort[] drops = _metadata.GetPossibleDrops(monster.ArchetypeId) ?? [];
            CodexModalState state = new();
            state.ShowMonster(monster.ArchetypeId);
            HashSet<ushort> reached = this.Reached(state, height, CodexModalTab.Bestiary, static s => s.SelectedCompendiumItemId, s => s.ShowMonster(monster.ArchetypeId));
            missing.AddRange(drops.Where(d => !reached.Contains(d)).Select(d => $"{monster.Id}: {d}"));
        }

        missing.Should().BeEmpty();
    }

    [Theory]
    [InlineData(720)]
    [InlineData(560)]
    public void Compendium_EveryMaterialOfEveryRecipe_IsReachedOnItsItemsPage(int height)
    {
        List<string> missing = [];
        ILookup<uint, CraftingRecipe> byOutput = _world.Items.Rules.Recipes.All.ToArray().ToLookup(static r => r.Output.ItemId);
        foreach (IGrouping<uint, CraftingRecipe> item in byOutput)
        {
            ushort id = (ushort)item.Key;
            CodexModalState state = new();
            state.ShowItem(id);
            HashSet<ushort> reached = this.Reached(state, height, CodexModalTab.Compendium, static s => s.SelectedCompendiumItemId, s => s.ShowItem(id));
            missing.AddRange(item.SelectMany(static r => r.Ingredients).Select(static i => (ushort)i.ItemId).Distinct()
                .Where(m => !reached.Contains(m)).Select(m => $"{id}: {m}"));
        }

        missing.Should().BeEmpty();
    }

    [Theory]
    [InlineData(CodexBestiaryFilter.Overworld, false)]
    [InlineData(CodexBestiaryFilter.Cavern, true)]
    public void Bestiary_FilterByPlace_ListsEverySpeciesThatLivesThere(CodexBestiaryFilter filter, bool cavern)
    {
        CodexModalState state = new() { ActiveTab = CodexModalTab.Bestiary };
        CodexModalLayout layout = CodexModalLayout.Compute(Width, 720);
        RectangleF chip = new CodexBestiaryLayout(layout).FilterRect((int)filter);
        _ = _codex.HandleClick(new Vector2(chip.X + 2f, chip.Y + 2f), state, Width, 720);

        HashSet<ushort> listed = [];
        for (int notch = 0; notch < 60; notch++)
        {
            // Every column of the wall, and no click on its scroll bar.
            for (float y = chip.Bottom + 6f; y < layout.LeftPane.Bottom; y += 16f)
            {
                for (float x = layout.LeftPane.X + 30f; x < new CodexBestiaryLayout(layout).Track.X; x += CreatureCell.Width + ItemCell.Gap)
                {
                    _ = _codex.HandleClick(new Vector2(x, y), state, Width, 720);
                    _ = listed.Add(state.SelectedMonsterArchetypeId);
                }
            }

            _codex.HandleScroll(1, new Vector2(layout.LeftPane.X + 60f, layout.LeftPane.Bottom - 60f), state, Width, 720);
        }

        listed.Remove(0);
        listed.Should().BeEquivalentTo(_world.Monsters.Current.Definitions.ToArray()
            .Where(m => m.PreferredBiomes.Any(b => b == BiomeKind.Cavern == cavern))
            .Select(static m => m.ArchetypeId));
    }

    [Fact]
    public void Drops_OfABoss_BeginWithItsOwnPieceAndItsTrophy()
    {
        GameEconomy economy = GameEconomy.LoadFromDirectory(RepositoryPaths.ConfigDirectory);
        foreach (MonsterDefinition boss in _world.Monsters.Current.Definitions.ToArray().Where(static m => m.IsBoss))
        {
            economy.Loot.TryGet(boss.LootTableId!, out Carbon.Economy.Loot.LootTable? table).Should().BeTrue();
            ushort[] drops = _metadata.GetPossibleDrops(boss.ArchetypeId)!;

            drops[0].Should().Be((ushort)table!.SignatureItemId, boss.Id);
            economy.ItemRules.ItemCatalog.TryGet(drops[1], out ItemCatalogEntry? second).Should().BeTrue();
            second!.Tags.Should().Contain("boss", boss.Id);
        }
    }

    // Clicks everywhere on the right pane, at every place the wheel can bring it to, and notes the items that opened.
    private HashSet<ushort> Reached(
        CodexModalState state, int height, CodexModalTab tab, Func<CodexModalState, ushort> opened, Action<CodexModalState> back)
    {
        CodexModalLayout layout = CodexModalLayout.Compute(Width, height);
        Vector2 middle = new(layout.RightPane.Right - 60f, layout.RightPane.Y + (layout.RightPane.Height * 0.7f));
        ushort start = state.SelectedCompendiumItemId;
        HashSet<ushort> reached = [];
        for (int notch = 0; notch < 40; notch++)
        {
            for (float y = layout.RightPane.Y + 4f; y < layout.RightPane.Bottom; y += 14f)
            {
                // Short of the scroll bar, whose clicks would undo the wheel.
                for (float x = layout.RightPane.X + 4f; x < layout.RightPane.Right - 30f; x += 18f)
                {
                    _ = _codex.HandleClick(new Vector2(x, y), state, Width, height);
                    ushort item = opened(state);
                    bool moved = state.ActiveTab != tab || item != start;
                    if (moved)
                    {
                        if (state.ActiveTab == CodexModalTab.Compendium)
                        {
                            _ = reached.Add(item);
                        }

                        state.SelectedCompendiumItemId = start;
                        back(state);
                    }
                }
            }

            // Both a column of its own and a grid under the facts take the wheel where they are.
            _codex.HandleScroll(1, middle, state, Width, height);
        }

        return reached;
    }

    // Every monster known in full with its drops, every biome entered and every item found.
    private void Discover()
    {
        CodexSession codex = _world.Parts.Services.Codex;
        ushort[] species = [.. _world.Monsters.Current.Definitions.ToArray().Select(m => m.ArchetypeId)];
        List<ushort> owners = [];
        List<ushort> drops = [];
        foreach (ushort archetype in species)
        {
            foreach (ushort drop in _metadata.GetPossibleDrops(archetype) ?? [])
            {
                owners.Add(archetype);
                drops.Add(drop);
            }
        }

        using CodexChangedEvent status = new()
        {
            DiscoveredBiomeMask = ushort.MaxValue,
            Kills = [.. species.Select(static id => new CodexKillWire { ArchetypeId = id, Kills = 100U })],
            DiscoveredItemIds = [.. _world.Items.Rules.ItemCatalog.All.ToArray().Select(i => (ushort)i.Id)],
            Drops = [.. owners.Zip(drops, static (owner, item) => new CodexDropWire { ArchetypeId = owner, ItemId = item })],
        };
        codex.OnStatus(status);
    }
}
