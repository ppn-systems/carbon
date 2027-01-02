// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Adventures.Codex;
using Carbon.Contracts.Adventures.Codex.S2C;
using Carbon.Creatures.Definitions;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Economy;
using Carbon.App.Hud.Codex;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Codex.Bestiary;
using Carbon.App.Hud.Codex.Compendium;
using Carbon.App.Hud.Codex.Effects;
using Carbon.App.Hud.Codex.Places;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Hud.ItemCells.Cards;
using Carbon.App.Networking.Activities;
using Carbon.App.Networking.Configuration;
using Carbon.App.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.App.Ui.Controls.Layout;
using Carbon.App.Ui.Controls.Text;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Progression.Achievements;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The codex: its wheel, its secrets and its steady frames (prompt 178).</summary>
[Collection("GameText")]
public sealed class CodexWindowTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    // Short enough that every list of the codex has more than it shows.
    private const int LowHeight = 330;

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly GeometryBatch _geometry;
    private readonly NineSliceUiSkin _skin;
    private readonly Texture2D _atlasTexture;
    private readonly BitmapFont _font;
    private readonly GameFontSet _fonts;
    private readonly MultiplayerSession _world = new(new ServerOptions(), TestMachine.Paths());
    private readonly CodexModalWidget _codex;
    private readonly ILocalizer _previous = GameText.Current;
    private readonly Localizer _localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory(TestMachine.Resources)!));

    public CodexWindowTests()
    {
        _codex = new CodexModalWidget(_world, _world, _world.Codex, _world.Achievements);
        _ = _localizer.SetLanguage("en");
        GameText.Current = _localizer;
        _sprites = new SpriteBatch(_device);
        _geometry = new GeometryBatch(_device);
        _skin = NineSliceUiSkin.Load(_device, TestMachine.Resources);
        _atlasTexture = new Texture2D(_device.Gl, _device.StateCache, 16, 16);
        BitmapFontAtlas atlas = new(_atlasTexture);
        for (char c = ' '; c <= '~'; c++)
        {
            atlas.AddGlyph(new FontGlyph(c, new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8f));
        }

        _font = new BitmapFont("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
        _fonts = new GameFontSet(_font);
        _world.Feature<GameConfigSession>().Apply(ShippedConfig.Catalog("items", "food", "recipes", "enhancement", "repair", "monsters", "progression", "enchantments", "status_effects", "skills"));
    }

    public void Dispose()
    {
        GameText.Current = _previous;
        _fonts.Dispose();
        _font.Dispose();
        _atlasTexture.Dispose();
        _skin.Dispose();
        _geometry.Dispose();
        _sprites.Dispose();
        _device.Dispose();
        _world.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Theory]
    [InlineData(CodexModalTab.Bestiary)]
    [InlineData(CodexModalTab.Biomes)]
    [InlineData(CodexModalTab.Places)]
    [InlineData(CodexModalTab.Effects)]
    [InlineData(CodexModalTab.Compendium)]
    [InlineData(CodexModalTab.Achievements)]
    public void Wheel_TowardsThePlayer_ShowsLaterRowsAndStopsAtBothEnds(CodexModalTab tab)
    {
        CodexModalState state = new() { ActiveTab = tab, SelectedBiomeIndex = this.MostPeopledBiome(), SelectedAchievementGroup = AchievementGroup.Combat };
        ScrollRange range = ListOf(state);

        this.Wheel(state, 1);
        range.First.Should().Be(1);
        this.Wheel(state, -1);
        range.First.Should().Be(0);
        this.Wheel(state, -1);
        range.First.Should().Be(0);

        for (int i = 0; i < 400; i++)
        {
            this.Wheel(state, 1);
        }

        range.First.Should().Be(range.Max).And.BePositive();
    }

    [Theory]
    [InlineData(CodexModalTab.Bestiary)]
    [InlineData(CodexModalTab.Compendium)]
    public void Filter_Another_StartsAtTheTop(CodexModalTab tab)
    {
        CodexModalState state = new() { ActiveTab = tab };
        this.Wheel(state, 1);
        ListOf(state).First.Should().Be(1);
        CodexModalLayout layout = CodexModalLayout.Compute(Width, LowHeight);
        RectangleF chip = tab == CodexModalTab.Bestiary
            ? new CodexBestiaryLayout(layout).FilterRect(0)
            : new CodexCompendiumLayout(layout).FilterRect(0);

        _ = _codex.HandleClick(Centre(chip), state, Width, LowHeight);

        ListOf(state).First.Should().Be(0);
    }

    [Fact]
    public void UndiscoveredItem_GivesNeitherNameNorRarityNorFacts()
    {
        CraftingRecipe recipe = _world.Items.Rules.Recipes.All[0];
        uint id = recipe.Output.ItemId;
        CodexModalState state = Compendium(id);

        this.Draw(state);
        ItemCellState cell = CodexCompendiumPage.CellState(_world, _world, _world.Codex, id);

        cell.Empty.Should().BeTrue();
        cell.ItemId.Should().Be(0U);
        cell.Rarity.Should().Be(default(ColorRgba));
        _codex.Compendium.Detail.IsEmpty.Should().BeTrue();
        _codex.Compendium.Uses.IngredientCount.Should().Be(0);
        _codex.Compendium.Uses.SourceNames.Should().BeEmpty();
    }

    [Fact]
    public void DiscoveredItem_TellsWhatItsCardTells_AndItsSourcesOnlyOnce()
    {
        this.Discover();
        CraftingRecipe recipe = _world.Items.Rules.Recipes.All[0];
        uint id = recipe.Output.ItemId;
        ItemCard card = new();
        ItemSlot item = CodexItemDetail.Sample(_world, id);
        card.Fill(_world.Items, _world.Foods, in item, -1, default, heldSlot: -1);

        this.Draw(Compendium(id));

        List<string> shown = Lines(_codex.Compendium.Detail);
        List<string> expected = Lines(card.Content);
        shown.Should().NotBeEmpty();
        shown.Should().BeSubsetOf(expected);
        expected.Except(shown).Should().HaveCountLessThanOrEqualTo(1, "only the line of sources stands beside the card");
        _codex.Compendium.Uses.IngredientCount.Should().BePositive();
    }

    [Fact]
    public void DiscoveredItemWithSources_NamesThemBesideTheCardOnly()
    {
        this.Discover();
        ItemCatalogEntry item = _world.Items.Rules.ItemCatalog.All.ToArray().First(static i => ItemSources.All.ContainsKey(i.Code));

        this.Draw(Compendium(item.Id));

        _codex.Compendium.Uses.SourceNames.Should().NotBeEmpty();
        Lines(_codex.Compendium.Detail).Should().NotContain(ItemSources.Line(item.Code));
    }

    [Fact]
    public void NeverEnteredBiome_HasNoName()
    {
        CodexDiscovery.BiomeNameKey(_world, _world.Codex, BiomeKind.Cavern).Should().Be("codex.unknown_entry");

        this.Discover();

        CodexDiscovery.BiomeNameKey(_world, _world.Codex, BiomeKind.Cavern).Should().Be(CodexBiomeNames.Key(BiomeKind.Cavern));
    }

    [Theory]
    [InlineData(0U, false, false, false, false)]
    [InlineData(1U, false, true, false, false)]
    [InlineData(5U, false, true, true, false)]
    [InlineData(10U, false, true, true, true)]
    [InlineData(1U, true, true, true, true)]
    public void MonsterKnowledge_GrowsWithKills(uint kills, bool boss, bool seen, bool traits, bool drops)
    {
        CodexMonsterKnowledge knows = new(kills, boss, Creative: false);

        (knows.Seen, knows.Traits, knows.Drops).Should().Be((seen, traits, drops));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void CodexTexts_TellNoRate(string language)
    {
        _localizer.SetLanguage(language).Should().BeTrue();
        string[] keys = ["codex.drops_header", "codex.drops_none", "codex.knowledge.drops", "codex.sources_header", "codex.places_header"];

        foreach (string key in keys)
        {
            GameText.Get(key).Should().NotBe(key).And.NotContain("%");
        }
    }

    [Fact]
    public void BestiaryDrop_Clicked_OpensItInTheCompendium()
    {
        this.Discover();
        CodexModalState state = new() { ActiveTab = CodexModalTab.Bestiary };
        CodexModalLayout layout = CodexModalLayout.Compute(Width, Height);
        this.Draw(state);

        _ = _codex.HandleClick(Centre(this.FirstDrop(layout)), state, Width, Height);

        state.ActiveTab.Should().Be(CodexModalTab.Compendium);
        state.SelectedCompendiumItemId.Should().Be((ushort)_world.Items.Rules.Recipes.All[0].Output.ItemId);
    }

    [Theory]
    [InlineData(CodexModalTab.Bestiary)]
    [InlineData(CodexModalTab.Biomes)]
    [InlineData(CodexModalTab.Places)]
    [InlineData(CodexModalTab.Effects)]
    [InlineData(CodexModalTab.Compendium)]
    [InlineData(CodexModalTab.Achievements)]
    public void HoveredRow_SteadyFrames_AllocateNothing(CodexModalTab tab)
    {
        this.Discover();
        CodexModalState state = new() { ActiveTab = tab, SelectedBiomeIndex = this.MostPeopledBiome() };
        CodexModalLayout layout = CodexModalLayout.Compute(Width, Height);
        Vector2 mouse = Centre(tab switch
        {
            CodexModalTab.Bestiary => new CodexBestiaryLayout(layout).Wall(Sized()).TryGet(0, 1, out _, out RectangleF cell) ? cell : default,
            CodexModalTab.Biomes => new CodexAtlasLayout(layout).TileRect(0),
            CodexModalTab.Places => new CodexPlacesLayout(layout).Wall(Sized()).TryGet(0, 1, out _, out RectangleF place) ? place : default,
            CodexModalTab.Effects => new CodexEffectsLayout(layout).Wall(Sized()).TryGet(0, 1, out _, out RectangleF effect) ? effect : default,
            CodexModalTab.Compendium => new CodexCompendiumLayout(layout).CellRect(0),
            CodexModalTab.Achievements or _ => new CodexAchievementsLayout(layout).GroupRect(0),
        });

        this.Allocated(() => this.Draw(state, mouse)).Should().Be(0L);
    }

    [Fact]
    public void HoveredCreatureOfALand_WithItsTip_AllocatesNothing()
    {
        this.Discover();
        CodexModalState state = new() { ActiveTab = CodexModalTab.Biomes, SelectedBiomeIndex = this.MostPeopledBiome() };
        CodexCellGrid natives = new CodexAtlasLayout(CodexModalLayout.Compute(Width, Height)).Natives(Sized());
        _ = natives.TryGet(0, 1, out _, out RectangleF cell);
        Vector2 mouse = Centre(cell);

        this.Allocated(() => this.Draw(state, mouse)).Should().Be(0L);
    }

    [Fact]
    public void HoveredIngredientAndDrop_WithTheirCards_AllocateNothing()
    {
        this.Discover();
        CodexModalLayout layout = CodexModalLayout.Compute(Width, Height);
        CodexModalState compendium = Compendium(_world.Items.Rules.Recipes.All[0].Output.ItemId);
        CodexModalState bestiary = new() { ActiveTab = CodexModalTab.Bestiary };

        this.Allocated(() => this.Draw(compendium, Centre(new CodexCompendiumLayout(layout).IngredientBounds(0, scrolls: false) with { Height = ItemRow.Height }))).Should().Be(0L);
        // Worked out before the frames: the helper itself allocates.
        Vector2 drop = Centre(this.FirstDrop(layout));
        this.Allocated(() => this.Draw(bestiary, drop)).Should().Be(0L);
    }

    private static ScrollRange Sized()
    {
        ScrollRange range = new();
        range.Resize(1, 1);
        return range;
    }

    private static ScrollRange ListOf(CodexModalState state) => state.ActiveTab switch
    {
        CodexModalTab.Bestiary => state.BestiaryScroll,
        CodexModalTab.Biomes => state.AtlasScroll,
        CodexModalTab.Places => state.PlaceScroll,
        CodexModalTab.Effects => state.EffectScroll,
        CodexModalTab.Compendium => state.CompendiumScroll,
        CodexModalTab.Achievements or _ => state.AchievementScroll,
    };

    private static CodexModalState Compendium(uint itemId) =>
        new() { ActiveTab = CodexModalTab.Compendium, SelectedCompendiumItemId = (ushort)itemId };

    private static List<string> Lines(ItemCardContent content)
    {
        List<UiTextLine> lines = [];
        content.CopyLines(lines);
        return lines.ConvertAll(static line => line.Text);
    }

    private static Vector2 Centre(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));

    // The first drop of the monster the bestiary opens with, which stands under all its places.
    private RectangleF FirstDrop(CodexModalLayout layout)
    {
        CodexCellGrid grid = new CodexBestiaryLayout(layout).Drops(_world.Monsters.Current.Definitions[0].PreferredBiomes.Count, Sized());
        _ = grid.TryGet(0, 1, out _, out RectangleF cell);
        return cell;
    }

    private int MostPeopledBiome()
    {
        int[] count = new int[CodexBiomeNames.Count];
        foreach (MonsterDefinition monster in _world.Monsters.Current.Definitions)
        {
            foreach (BiomeKind biome in monster.PreferredBiomes.Distinct())
            {
                count[(int)biome]++;
            }
        }

        return Array.IndexOf(count, count.Max());
    }

    private void Wheel(CodexModalState state, int notches) =>
        _codex.HandleScroll(notches, new Vector2(Width * 0.5f, LowHeight * 0.5f), state, Width, LowHeight);

    private void Draw(CodexModalState state, Vector2? mouse = null) =>
        _codex.Render(new WindowFrame(null, _sprites, _geometry, _skin, _fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, mouse, 0f, 1f), state, pointerDown: false);

    // Every monster known in full with one drop, every biome entered and every item found.
    private void Discover()
    {
        CodexSession codex = _world.Parts.Services.Codex;
        ushort[] species = [.. _world.Monsters.Current.Definitions.ToArray().Select(m => m.ArchetypeId)];
        ushort drop = (ushort)_world.Items.Rules.Recipes.All[0].Output.ItemId;
        using CodexChangedEvent status = new()
        {
            DiscoveredBiomeMask = ushort.MaxValue,
            Kills = [.. species.Select(static id => new CodexKillWire { ArchetypeId = id, Kills = 100U })],
            DiscoveredItemIds = [.. _world.Items.Rules.ItemCatalog.All.ToArray().Select(i => (ushort)i.Id)],
            Drops = [.. species.Select(id => new CodexDropWire { ArchetypeId = id, ItemId = drop })],
        };
        codex.OnStatus(status);
    }

    // What 50 frames allocate once the window is in steady state.
    private long Allocated(Action frame) => AllocationProbe.Measure(50, warmupIterations: 50, _ => frame()).Bytes;
}
