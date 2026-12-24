// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.LuckyWheel;
using Carbon.Desktop.Networking.Crafting;
using Carbon.Items.Enchanting;
using Carbon.Items.LuckyWheel;
using System.Numerics;
using Carbon.Items.Catalog;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Items.Containers;
using System.Collections.Generic;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Desktop.Networking.Codex;
using Carbon.Creatures.Definitions;
using Carbon.Contracts.Items.S2C;
using System.Reflection;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>An open window that nothing changed in draws a frame without allocating.</summary>
[Collection("GameText")]
public sealed class WindowAllocationTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly GeometryBatch _geometry;
    private readonly NineSliceUiSkin _skin;
    private readonly Texture2D _atlasTexture;
    private readonly BitmapFont _font;
    private readonly MultiplayerSession _world = new(new DesktopOptions());
    private readonly CodexModalWidget _codex = new();
    private readonly CharacterSheetModalWidget _sheet = new();
    private readonly LuckyWheelModalWidget _wheel = new();
    private readonly ForgeAnvilModalWidget _forge = new();

    private readonly ILocalizer _previous = GameText.Current;
    private readonly Localizer _localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));

    public WindowAllocationTests()
    {
        _ = _localizer.SetLanguage("en");
        GameText.Current = _localizer;
        _sprites = new SpriteBatch(_device);
        _geometry = new GeometryBatch(_device);
        _skin = NineSliceUiSkin.Load(_device);
        _atlasTexture = new Texture2D(_device.Gl, _device.StateCache, 16, 16);
        BitmapFontAtlas atlas = new(_atlasTexture);
        for (char c = ' '; c <= '~'; c++)
        {
            atlas.AddGlyph(new FontGlyph(c, new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8f));
        }

        _font = new BitmapFont("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
        _world.ApplyConfigCatalog(ShippedConfig.Catalog("items", "food", "recipes", "enhancement", "repair", "monsters", "progression", "enchantments", "lucky_wheel"));
        this.Discover();
    }

    public void Dispose()
    {
        GameText.Current = _previous;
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
    [InlineData(CodexModalTab.Compendium)]
    [InlineData(CodexModalTab.Biomes)]
    [InlineData(CodexModalTab.Achievements)]
    public void Codex_UnchangedFrames_AllocateNothing(CodexModalTab tab)
    {
        _world.Monsters.Current.Count.Should().BeGreaterThan(0);
        _world.Items.Rules.ItemCatalog.All.Length.Should().BeGreaterThan(0);
        CodexModalState state = new() { ActiveTab = tab };

        this.Allocated(() => this.DrawCodex(state)).Should().Be(0L);
    }

    [Fact]
    public void Codex_SelectedItemWithARecipeAndDiscovered_AllocatesNothing()
    {
        // A crafted item, so the inspector draws its stats and its recipe.
        CraftingRecipe recipe = _world.Items.Rules.Recipes.All[0];
        CodexModalState state = new() { ActiveTab = CodexModalTab.Compendium, SelectedCompendiumItemId = (ushort)recipe.Output.ItemId };

        this.Allocated(() => this.DrawCodex(state)).Should().Be(0L);
    }

    [Fact]
    public void CharacterSheet_UnchangedFrames_AllocateNothing()
    {
        _world.Progression.Current.Should().NotBeNull();

        this.Allocated(this.DrawSheet).Should().Be(0L);
    }

    [Fact]
    public void LuckyWheel_UnchangedFrames_AllocateNothing()
    {
        LuckyWheelTable table = _world.Items.Rules.LuckyWheel;
        table.IsConfigured.Should().BeTrue();
        this.Put(0, table.TicketItemId, 20);
        _wheel.OnOpened(_world);

        this.Allocated(this.DrawWheel).Should().Be(0L);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    public void LuckyWheel_ShowingWhatWasWon_AllocatesNothing(int spins)
    {
        _wheel.OnOpened(_world);
        this.DrawWheel();
        byte[] wedges = new byte[spins];
        this.Private<AnvilSession>("_anvil").LuckyWheel.ApplyReply(new LuckyWheelOutcomeView(OpStatus.Ok, LuckyWheelError.None, (byte)spins, wedges));
        this.DrawWheel();
        _wheel.HandleEscape(_world).Should().BeTrue("the running spin is skipped");
        _wheel.IsShowcaseOpen.Should().BeTrue();

        this.Allocated(this.DrawWheel).Should().Be(0L);
    }

    [Fact]
    public void Enchanting_AnEnchantedItemWithItsScrolls_AllocatesNothing()
    {
        ItemEnchantments none = default;
        none.TryAppend(new EnchantLine(_world.Items.Rules.Enchantments.All[0].Id, 1), out ItemEnchantments enchanted).Should().BeTrue();
        using InventorySlotChanged sword = new()
        {
            SlotIndex = 0,
            ItemId = (ushort)StarterGameCatalog.IronSword,
            Count = 1,
            Durability = 100f,
            EnchantLines = enchanted.PackedLines,
            EnchantCount = enchanted.AppliedCount,
        };
        this.Private<InventorySession>("_inventory").OnSlotChanged(sword);
        _world.Items.Rules.ItemCatalog.TryGetByCode("enchant_scroll_minor", out ItemCatalogEntry? scroll).Should().BeTrue();
        this.Put(1, scroll!.Id, 3);
        _forge.EnchantMode = true;
        _forge.ResolveTargetSlot(_world).Should().Be(0);

        this.Allocated(this.DrawForge).Should().Be(0L);
    }

    [Fact]
    public void Codex_LanguageChanges_TheNextFrameSaysSo()
    {
        CraftingRecipe recipe = _world.Items.Rules.Recipes.All[0];
        CodexModalState state = new() { ActiveTab = CodexModalTab.Compendium, SelectedCompendiumItemId = (ushort)recipe.Output.ItemId };
        this.DrawCodex(state);
        string english = this.DetailText();

        _ = _localizer.SetLanguage("vi");
        this.DrawCodex(state);

        this.DetailText().Should().NotBe(english);
    }

    [Fact]
    public void Codex_AnotherItemIsSelected_TheNextFrameShowsIt()
    {
        ReadOnlySpan<CraftingRecipe> recipes = _world.Items.Rules.Recipes.All;
        CodexModalState state = new() { ActiveTab = CodexModalTab.Compendium, SelectedCompendiumItemId = (ushort)recipes[0].Output.ItemId };
        uint other = _world.Items.Rules.Recipes.All[1].Output.ItemId;
        this.DrawCodex(state);
        string first = this.DetailText();

        state.SelectedCompendiumItemId = (ushort)other;
        this.DrawCodex(state);

        this.DetailText().Should().NotBe(first);
    }

    [Fact]
    public void Codex_ArmorIsPutOn_TheNextFrameComparesWithIt()
    {
        (ushort looked, ushort worn) = this.TwoPiecesForOneSlot();
        CodexModalState state = new() { ActiveTab = CodexModalTab.Compendium, SelectedCompendiumItemId = looked };
        this.DrawCodex(state);
        string alone = this.DetailText();

        ItemSlot[] bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _world.Items.Rules.Items.TryGet(worn, out ItemArchetype? piece).Should().BeTrue();
        int slot = PlayerInventoryLayout.GetQuickEquipSlotIndex(bag, piece!.EquipSlot);
        using InventorySlotChanged change = new() { SlotIndex = (ushort)slot, ItemId = worn, Count = 1, Durability = piece.MaxDurability };
        this.Private<InventorySession>("_inventory").OnSlotChanged(change);
        this.DrawCodex(state);

        this.DetailText().Should().NotBe(alone);
    }

    [Fact]
    public void Codex_AnotherKillIsCounted_TheNextFrameShowsIt()
    {
        CodexModalState state = new() { ActiveTab = CodexModalTab.Bestiary };
        this.DrawCodex(state);
        long unchanged = this.Allocated(() => this.DrawCodex(state));

        this.Discover(101U);
        long before = GC.GetAllocatedBytesForCurrentThread();
        this.DrawCodex(state);

        unchanged.Should().Be(0L);
        (GC.GetAllocatedBytesForCurrentThread() - before).Should().BePositive("the row and the kill count are written again");
    }

    private (ushort Looked, ushort Worn) TwoPiecesForOneSlot()
    {
        ReadOnlySpan<ItemCatalogEntry> catalog = _world.Items.Rules.ItemCatalog.All;
        for (int i = 0; i < catalog.Length; i++)
        {
            for (int j = 0; j < catalog.Length; j++)
            {
                if (i != j &&
                    _world.Items.Rules.Items.TryGet(catalog[i].Id, out ItemArchetype? a) &&
                    _world.Items.Rules.Items.TryGet(catalog[j].Id, out ItemArchetype? b) &&
                    a.Category == ItemCategory.Armor && b.Category == ItemCategory.Armor && a.EquipSlot == b.EquipSlot)
                {
                    return ((ushort)catalog[i].Id, (ushort)catalog[j].Id);
                }
            }
        }

        throw new InvalidOperationException("The shipped items hold no two pieces of armor for one slot.");
    }

    private string DetailText()
    {
        CodexCompendiumPage page = (CodexCompendiumPage)typeof(CodexModalWidget)
            .GetField("_compendiumPage", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_codex)!;
        List<ItemTooltipLine> lines = (List<ItemTooltipLine>)typeof(CodexCompendiumPage)
            .GetField("_detailLines", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page)!;
        return string.Join('\n', lines.ConvertAll(static line => line.Text));
    }

    private void Put(int slot, uint itemId, int count)
    {
        using InventorySlotChanged change = new() { SlotIndex = (ushort)slot, ItemId = (ushort)itemId, Count = count };
        this.Private<InventorySession>("_inventory").OnSlotChanged(change);
    }

    private void DrawWheel() =>
        _wheel.Render(_sprites, _geometry, _skin, _fonts ??= new GameFontSet(_font), null, Matrix4x4.Identity, _world, Width, Height, null, 0f);

    private void DrawForge()
    {
        _sprites.Begin(DepthSortMode.Immediate);
        _forge.DrawSkin(_sprites, _skin, _world, _world, Width, Height, null);
        _sprites.End();
        _geometry.Begin(Matrix4x4.Identity);
        _forge.DrawGeometry(_geometry, _world, null, Width, Height);
        _geometry.End();
        _sprites.Begin(DepthSortMode.Immediate);
        _forge.DrawText(_sprites, _font, _world, _world, Width, Height, null);
        _sprites.End();
    }

    private T Private<T>(string field) =>
        (T)typeof(MultiplayerSession).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_world)!;

    // Every monster killed often enough for its whole page, and every item found.
    private void Discover(uint killed = 100U)
    {
        CodexSession codex = this.Private<CodexSession>("_codex");
        ReadOnlySpan<MonsterDefinition> monsters = _world.Monsters.Current.Definitions;
        ushort[] species = new ushort[monsters.Length];
        uint[] kills = new uint[monsters.Length];
        for (int i = 0; i < monsters.Length; i++)
        {
            species[i] = monsters[i].ArchetypeId;
            kills[i] = killed;
        }

        ReadOnlySpan<ItemCatalogEntry> catalog = _world.Items.Rules.ItemCatalog.All;
        ushort[] items = new ushort[catalog.Length];
        for (int i = 0; i < catalog.Length; i++)
        {
            items[i] = (ushort)catalog[i].Id;
        }

        using CodexStatusSync status = new() { MonsterArchetypeIds = species, MonsterKillCounts = kills, DiscoveredItemIds = items };
        codex.OnStatus(status);
    }

    // The smallest of several runs of frames: a runtime tier-up may allocate once on the measuring thread.
    private long Allocated(Action frame)
    {
        for (int i = 0; i < 20; i++)
        {
            frame();
        }

        long smallest = long.MaxValue;
        for (int round = 0; round < 5; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 10; i++)
            {
                frame();
            }

            smallest = Math.Min(smallest, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        return smallest;
    }

    private void DrawCodex(CodexModalState state) =>
        _codex.Render(_sprites, _geometry, _skin, _font, Matrix4x4.Identity, _world, null, state, Width, Height, null, 0f);

    private void DrawSheet()
    {
        _sprites.Begin(DepthSortMode.Immediate);
        _sheet.DrawSkin(_sprites, _skin, _world, Width, Height, null);
        _sprites.End();
        _geometry.Begin(Matrix4x4.Identity);
        _sheet.DrawGeometry(_geometry, _world, Width, Height);
        _geometry.End();
        _sprites.Begin(DepthSortMode.Immediate);
        _sheet.DrawText(_sprites, _fonts ??= new GameFontSet(_font), _world, Width, Height);
        _sprites.End();
    }

    private GameFontSet? _fonts;
}
