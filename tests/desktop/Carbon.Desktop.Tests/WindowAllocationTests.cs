// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Adventures.Codex;
using Carbon.Contracts.Adventures.Codex.S2C;
using Carbon.Contracts.Adventures.LuckyWheel;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Entities.Growth;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Contracts.Items.Traders;
using Carbon.Contracts.Maps.Environment.S2C;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Chat.S2C;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Friends.S2C;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Guilds.S2C;
using Carbon.Contracts.Social.Notices;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Activities.Festivals;
using Carbon.Desktop.Hud.Build;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Character.Attributes;
using Carbon.Desktop.Hud.Character.Skills;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.Economy.Auction;
using Carbon.Desktop.Hud.Economy.LuckyWheel;
using Carbon.Desktop.Hud.Economy.PlayerTrade;
using Carbon.Desktop.Hud.Economy.Repair;
using Carbon.Desktop.Hud.Economy.Smelting;
using Carbon.Desktop.Hud.Economy.Storage;
using Carbon.Desktop.Hud.Economy.Trade;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Inventory.Catalog;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Minimap.Travel;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Social.Mail;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Networking.Activities;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.Social;
using Carbon.Desktop.Networking.World.Lifecycle;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Economy.Seasons;
using Carbon.Economy.Trading;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.LuckyWheel;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>An open window that nothing changed in draws a frame without allocating.</summary>
[Collection("GameText")]
public sealed class WindowAllocationTests : IDisposable
{
    // Long after the card has faded in, so it is drawn.
    private const float CardShown = 1f;
    private const int Width = 1280;
    private const int Height = 720;

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly GeometryBatch _geometry;
    private readonly NineSliceUiSkin _skin;
    private readonly Texture2D _atlasTexture;
    private readonly BitmapFont _font;
    private readonly MultiplayerSession _world = new(new ServerOptions(), new PathOptions());
    private readonly CodexModalWidget _codex;
    private readonly CharacterSheetModalWidget _sheet;
    private readonly LuckyWheelModalWidget _wheel;
    private readonly ForgeAnvilModalWidget _forge;
    private readonly CraftingModalWidget _crafting;

    private readonly ILocalizer _previous = GameText.Current;
    private readonly Localizer _localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));

    public WindowAllocationTests()
    {
        _codex = new CodexModalWidget(_world, _world, _world.Codex, _world.Achievements);
        _forge = new ForgeAnvilModalWidget(_world, _world, new ItemCardFactory(_world, _world));
        _crafting = new CraftingModalWidget(_world, _world, _world, _world, new ItemCardFactory(_world, _world));
        _sheet = new CharacterSheetModalWidget(_world, _world, _world, _world.Achievements);
        _wheel = new LuckyWheelModalWidget(_world, _world, _world, _world.LuckyWheel, new ItemCardFactory(_world, _world));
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
        _world.Feature<GameConfigSession>().Apply(ShippedConfig.Catalog("items", "food", "recipes", "enhancement", "repair", "monsters", "progression", "enchantments", "lucky_wheel"));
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
    public void WorldMap_AHoveredPinRow_AllocatesNothing()
    {
        _world.ReplicatedWorld.ChunkWorld = new ChunkWorld2D(new ProceduralWorldGenerator(9001UL), 32);
        ExploredMap archive = new(string.Empty);
        _ = archive.Pins.Add(30f, 30f, MapPinIconKind.Home, "Camp");
        MapPinEntry pin = archive.Pins.Add(-20f, 12f, MapPinIconKind.Treasure, "A long name that the row cuts")!;
        archive.Way.RecordDeath(new Vector2(64f, 64f), 16f);
        WorldMapUiState state = new() { ShowLegend = true };
        state.SelectPin(pin);
        WorldMapLayout layout = WorldMapLayout.Compute(Width, Height);
        WorldMapSidePanel.For(in layout, archive.Pins, archive.Way, state).List.TryGetRect(1, out RectangleF row).Should().BeTrue();
        Matrix4x4 projection = Matrix4x4.CreateOrthographicOffCenter(0f, Width, Height, 0f, -1f, 1f);
        GameFontSet fonts = _fonts ??= new GameFontSet(_font);
        using WorldMapModalWidget map = WorldMaps.Widget(_device, _world);

        this.Allocated(() => map.Render(_sprites, _geometry, projection, _skin, fonts, archive.Chunks, archive.Pins, archive.Way, state, Width, Height, row.Center))
            .Should().Be(0L);
    }

    [Fact]
    public void Waystone_AHoveredRow_AllocatesNothing()
    {
        HudUiState state = new();
        using HudOverlayRenderer hud = new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), state);
        hud.WaystoneWindow.Show("overworld", 12, 12);
        using (ListWaystonesReply list = WaystoneSample.List(WaystoneWindowLayout.Rows + 1))
        {
            _world.Feature<TravelSession>().OnListWaystonesReply(list);
        }

        WaystoneModalWidget widget = new();
        Matrix4x4 projection = Matrix4x4.CreateOrthographicOffCenter(0f, Width, Height, 0f, -1f, 1f);
        RectangleF panel = WaystoneWindowLayout.Panel(Width, Height);
        Vector2 over = WaystoneWindowLayout.Row(in panel, 1).Center;

        this.Allocated(() => widget.Render(_sprites, _geometry, _skin, _font, projection, _world.Travel, "overworld", hud.WaystoneWindow, Width,
            Height, over, false))
            .Should().Be(0L);
    }

    [Fact]
    public void CharacterSheet_UnchangedFrames_AllocateNothing()
    {
        _world.Progression.Current.Should().NotBeNull();

        this.Allocated(this.DrawSheet).Should().Be(0L);
    }

    [Fact]
    public void CharacterSheet_WithATipOpen_AllocatesNothing()
    {
        _world.Progression.Current.Should().NotBeNull();
        CharacterSheetLayout layout = CharacterSheetLayout.For(Width, Height);
        Vector2 armour = layout.ValueRow(10).Center;

        this.Allocated(() =>
        {
            _fonts ??= new GameFontSet(_font);
            HudWindowFrame frame = this.Frame(armour);
            _sheet.Render(in frame, pointerDown: false);
        }).Should().Be(0L);
    }

    [Fact]
    public void LuckyWheel_UnchangedFrames_AllocateNothing()
    {
        LuckyWheelTable table = _world.Items.Rules.LuckyWheel;
        this.Put(0, table.TicketItemId, 20);
        _wheel.OnOpened(_world.LuckyWheel);

        this.Allocated(this.DrawWheel).Should().Be(0L);
    }

    [Fact]
    public void LuckyWheel_WithAPointerOnAPrize_AllocatesNothing()
    {
        LuckyWheelTable table = _world.Items.Rules.LuckyWheel;
        _wheel.OnOpened(_world.LuckyWheel);
        _wheelPointer = LuckyWheelLayout.For(Width, Height).Grand(0).Center;

        this.Allocated(this.DrawWheel).Should().Be(0L);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    public void LuckyWheel_ShowingWhatWasWon_AllocatesNothing(int spins)
    {
        _wheel.OnOpened(_world.LuckyWheel);
        this.DrawWheel();
        byte[] wedges = new byte[spins];
        this._world.Parts.Hero.LuckyWheel.ApplyReply(new LuckyWheelOutcomeView(OpStatus.Ok, LuckyWheelError.None, (byte)spins, wedges));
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
        using InventorySlotChangedEvent sword = new()
        {
            Slot = new ItemSlotWire
            {
                SlotIndex = 0,
                Stack = new ItemStackWire
                {
                    ItemId = (ushort)StarterGameCatalog.IronSword,
                    Quantity = 1,
                    Durability = 100f,
                    EnchantLines = enchanted.PackedLines,
                    EnchantCount = enchanted.AppliedCount,
                },
            },
        };
        this._world.Parts.Carried.Inventory.OnSlotChanged(sword);
        _world.Items.Rules.ItemCatalog.TryGetByCode("enchant_scroll_minor", out ItemCatalogEntry? scroll).Should().BeTrue();
        this.Put(1, scroll!.Id, 3);
        _forge.EnchantMode = true;
        _forge.ResolveTargetSlot().Should().Be(0);

        this.Allocated(this.DrawForge).Should().Be(0L);
    }

    [Theory]
    [InlineData((int)ForgeTab.Enhance)]
    [InlineData((int)ForgeTab.Enchant)]
    [InlineData((int)ForgeTab.Gems)]
    public void Forge_WithAHoveredItem_AllocatesNothing(int tab)
    {
        this.Put(0, StarterGameCatalog.IronSword, 1);
        _forge.Tab = (ForgeTab)tab;
        _ = _forge.ResolveTargetSlot();
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        RectangleF row = ForgeAnvilLayout.GetGearCellRect(ox, oy, 0);
        Vector2 mouse = ForgeAnvilLayout.Center(in row);

        this.Allocated(() =>
        {
            this.DrawForge(mouse);
            ForgeFrame first = this.ForgeFrameOf(this.Frame(mouse));
            _forge.DrawCard(in first);
            ForgeFrame later = this.ForgeFrameOf(this.Frame(mouse, CardShown));
            _forge.DrawCard(in later);
        }).Should().Be(0L);
    }

    [Fact]
    public void Repair_WithAHoveredRow_AllocatesNothing()
    {
        using InventorySlotChangedEvent change = new() { Slot = new ItemSlotWire { SlotIndex = 0, Stack = new ItemStackWire { ItemId = (ushort)StarterGameCatalog.IronSword, Quantity = 1, Durability = 10f } } };
        this._world.Parts.Carried.Inventory.OnSlotChanged(change);
        RepairModalWidget repair = new(_world, new ItemCardFactory(_world, _world));
        RepairWindowState state = new();
        state.Begin(RepairVenue.Station);
        (float ox, float oy) = RepairLayout.Origin(Width, Height);
        RectangleF row = RepairLayout.ItemRowRect(ox, oy, 0);
        Vector2 mouse = CraftingModalLayout.Center(in row);
        _fonts ??= new GameFontSet(_font);

        this.Allocated(() =>
        {
            HudWindowFrame first = this.Frame(mouse);
            repair.Render(in first, state, _world, pointerDown: false);
            HudWindowFrame later = this.Frame(mouse, CardShown);
            repair.Render(in later, state, _world, pointerDown: false);
        }).Should().Be(0L);
        state.SelectedSlot.Should().Be(0, "the damaged sword is shown");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Crafting_WithAHoveredItem_AllocatesNothing(bool overAnIngredient)
    {
        CraftingRecipe recipe = _world.Items.Rules.Recipes.All[0];
        _crafting.Browser.Select((ushort)recipe.Id);
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(Width, Height);
        RectangleF target = overAnIngredient ? CraftingModalLayout.GetIngredientRect(in layout, 0) : ListRows.Of(CraftingModalLayout.GetListBounds(in layout), 1);
        Vector2 mouse = CraftingModalLayout.Center(in target);

        this.Allocated(() => this.DrawCrafting(mouse)).Should().Be(0L);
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
        using InventorySlotChangedEvent change = new() { Slot = new ItemSlotWire { SlotIndex = (ushort)slot, Stack = new ItemStackWire { ItemId = worn, Quantity = 1, Durability = piece.MaxDurability } } };
        this._world.Parts.Carried.Inventory.OnSlotChanged(change);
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
        AllocationWindow window = AllocationProbe.Start();
        this.DrawCodex(state);
        AllocationResult changed = window.Stop(1);

        unchanged.Should().Be(0L);
        changed.Bytes.Should().BePositive("the row and the kill count are written again");
    }

    [Fact]
    public void TradeWindow_WithStockBagCartAndSale_AllocatesNothing()
    {
        uint sword = StarterGameCatalog.IronSword;
        uint pickaxe = StarterGameCatalog.StonePickaxe;
        TraderView trader = TraderViews.Of(
            1UL, TraderKind.Blacksmith, 0L, DateTimeOffset.MaxValue,
            [(ushort)sword, (ushort)pickaxe], [1_500, 40], [3, 0],
            [(ushort)sword], [700], canRepair: true);
        this.PutInBag(0, sword, upgradeLevel: 2);
        this.PutInBag(1, sword);
        TradeBasket basket = new();
        basket.Cart.AddFromStock(0, trader, 2).Should().BeTrue();
        ItemSlot[] bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _world.CopyInventorySlots(bag);
        basket.Sale.AddFromBag(0, bag[0], trader, wholeStack: true).Should().BeTrue();
        TradeModalWidget widget = new(_world, _world);
        _world.Items.GetDisplayName(sword).Should().Be("Iron Sword", "the window draws the synced names");

        using GameFontSet fonts = new(_font);
        RectangleF row = TradeModalLayout.For(Width, Height, 2, 0).StockRow(1);
        Vector2 onARow = new(row.X + 8f, row.Y + 8f);

        this.Allocated(() =>
        {
            HudWindowFrame frame = new(
                null, _sprites, _geometry, _skin, fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, onARow, 0f, 1f);
            widget.Render(in frame, trader, basket, -1, 0, pointerDown: false);
        }).Should().Be(0L);
    }

    [Fact]
    public void TradeWindow_WithAFullBasket_AllocatesNothing()
    {
        uint sword = StarterGameCatalog.IronSword;
        ushort[] stock = new ushort[TraderCatalog.MaxSlots];
        int[] prices = new int[stock.Length];
        ushort[] left = new ushort[stock.Length];
        for (int i = 0; i < stock.Length; i++)
        {
            (stock[i], prices[i], left[i]) = ((ushort)sword, 10, 3);
        }

        TraderView trader = TraderViews.Of(
            1UL, TraderKind.Blacksmith, 0L, DateTimeOffset.MaxValue,
            stock, prices, left, [(ushort)sword], [700], canRepair: true);
        for (int i = 0; i < SaleBasket.MaxLines; i++)
        {
            this.PutInBag(i, sword, upgradeLevel: 2);
        }

        ItemSlot[] bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _world.CopyInventorySlots(bag);
        TradeBasket basket = new();
        for (int i = 0; i < SaleBasket.MaxLines; i++)
        {
            basket.Sale.AddFromBag(i, bag[i], trader, wholeStack: true).Should().BeTrue();
        }

        for (int i = 0; i < stock.Length; i++)
        {
            basket.Cart.AddFromStock(i, trader, 1).Should().BeTrue();
        }

        TradeModalWidget widget = new(_world, _world);
        using GameFontSet fonts = new(_font);

        this.Allocated(() =>
        {
            HudWindowFrame frame = new(
                null, _sprites, _geometry, _skin, fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, default, 0f, 1f);
            basket.Sync(trader, bag);
            widget.Render(in frame, trader, basket, -1, 0, pointerDown: false);
        }).Should().Be(0L);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void GuildVaultWindow_AllocatesNothing_WithAPointerOnALockedRoomOrTheLog(bool log, int asked)
    {
        this.PutInBag(0, StarterGameCatalog.IronSword, upgradeLevel: 2);
        ItemSlot[] slots = new ItemSlot[54];
        slots[0] = new ItemSlot(StarterGameCatalog.IronSword, 1, UpgradeLevel: 4);
        GuildVaultContents vault = new(
            2, 27, 1_840L, 1_000L, 5_000L, 3, slots, [new GuildVaultLine("Ann", GuildVaultLogKind.Donate, 0u, 100L, 5L)]);
        GuildVaultViewState view = new() { ShowLog = log, ConfirmDonate = asked - 1 };
        GuildVaultModalWidget widget = new(_world);
        using GameFontSet fonts = new(_font);
        GuildVaultLayout layout = GuildVaultLayout.For(Width, Height);
        Vector2 pointer = log ? layout.LogRow(0).Center : layout.Rooms.SlotRect(40).Center;

        this.Allocated(() =>
        {
            HudWindowFrame frame = new(
                null, _sprites, _geometry, _skin, fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, pointer, 0f, 1f);
            widget.Render(in frame, vault, view, pointerDown: false);
        }).Should().Be(0L);
    }

    [Fact]
    public void ChestWindow_AllocatesNothing_WithAPointerOnAStoredItem()
    {
        this.PutInBag(0, StarterGameCatalog.IronSword, upgradeLevel: 2);
        ItemSlot[] slots = new ItemSlot[54];
        slots[0] = new ItemSlot(StarterGameCatalog.IronSword, 1, UpgradeLevel: 4);
        ChestView chest = new(0, 0, 54, slots);
        ChestModalWidget widget = new(_world);
        ItemCardPopup card = new ItemCardFactory(_world, _world).Card();
        using GameFontSet fonts = new(_font);
        Vector2 pointer = ChestLayout.For(Width, Height, 54).SlotRect(0).Center;

        this.Allocated(() =>
        {
            HudWindowFrame frame = new(
                null, _sprites, _geometry, _skin, fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, pointer, 0f, 1f);
            widget.Render(in frame, chest, -1, -1, pointerDown: false);
            if (widget.TryGetHovered(pointer, chest, _world, Width, Height, out ItemSlot item, out RectangleF anchor, out int bagSlot))
            {
                card.Render(frame.CardSurface, in item, in anchor, bagSlot);
            }
        }).Should().Be(0L);
        card.Bounds.Width.Should().BeGreaterThan(0f, "the card of the hovered item was drawn");
    }

    [Fact]
    public void FurnaceWindow_AllocatesNothing_WhileItBurnsWithAPointerOnTheOre()
    {
        this.PutInBag(0, StarterGameCatalog.IronSword, upgradeLevel: 2);
        FurnaceView furnace = new(
            0, 0, (ushort)StarterGameCatalog.IronSword, 3, (ushort)StarterGameCatalog.IronSword, 2, (ushort)StarterGameCatalog.IronSword, 1,
            4, 8, 1f, 4f, true, DateTimeOffset.UnixEpoch);
        FurnaceModalWidget widget = new(_world);
        ItemCardPopup card = new ItemCardFactory(_world, _world).Card();
        using GameFontSet fonts = new(_font);
        Vector2 pointer = FurnaceLayout.For(Width, Height).Input.Center;

        this.Allocated(() =>
        {
            HudWindowFrame frame = new(
                null, _sprites, _geometry, _skin, fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, pointer, 0f, 1f);
            widget.Render(in frame, furnace, -1, DateTimeOffset.UnixEpoch.AddSeconds(1), pointerDown: false);
            if (widget.TryGetHovered(pointer, furnace, _world, Width, Height, out ItemSlot item, out RectangleF anchor, out int bagSlot))
            {
                card.Render(frame.CardSurface, in item, in anchor, bagSlot);
            }
        }).Should().Be(0L);
        card.Bounds.Width.Should().BeGreaterThan(0f, "the card of the hovered item was drawn");
    }

    [Fact]
    public void PlayerTradeWindow_AllocatesNothing_WithAPartnerItemHoveredAndTheCountdownRunning()
    {
        this.PutInBag(0, StarterGameCatalog.IronSword, upgradeLevel: 2);
        ItemSlot item = new(StarterGameCatalog.IronSword, 1, UpgradeLevel: 4);
        PlayerTradeView trade = new(
            1U, PlayerTradePhase.Locked, 2UL, "Ann", 1U, DateTimeOffset.UnixEpoch.AddSeconds(3), true, true, false, false, 250L, 1_000_000L,
            [new PlayerTradeLine(0, item)], [new PlayerTradeLine(0, item)]);
        PlayerTradeModalWidget widget = new(_world, new ItemCardFactory(_world, _world));
        using GameFontSet fonts = new(_font);
        Vector2 pointer = PlayerTradeLayout.For(Width, Height).Offer(mine: false).SlotRect(0).Center;

        this.Allocated(() =>
        {
            HudWindowFrame frame = new(
                null, _sprites, _geometry, _skin, fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, pointer, 0f, 1f);
            widget.Render(in frame, trade, DateTimeOffset.UnixEpoch, pointerDown: false);
        }).Should().Be(0L);
    }

    [Fact]
    public void Mailbox_AllocatesNothing_WhileItsMomentsPlay()
    {
        MailContents held = new(0, 1, [new MailEntry(1UL, false, false, "Ann", "hi", 5L, 60, [new ItemSlot(StarterGameCatalog.IronSword, 1)])], 20L, 30L, 2, 100_000L);
        MailContents taken = held with { Letters = [held.Letters[0] with { Gold = 0L, Items = [] }] };
        MailViewState opening = new() { Selected = 1UL };
        opening.Moments.Open(1UL);
        MailViewState claimed = new() { Selected = 1UL };
        claimed.Moments.Claim(held.Letters[0]);
        MailModalWidget widget = new(_world);
        using GameFontSet fonts = new(_font);

        foreach ((MailContents contents, MailViewState view) in new[] { (held, opening), (taken, claimed) })
        {
            this.Allocated(() =>
            {
                // A tenth of a second in: the seal half broken, the parcel on its way up.
                HudWindowFrame frame = new(
                    null, _sprites, _geometry, _skin, fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, null, 0f, 1f);
                widget.Render(in frame, contents, view, pointerDown: false);
            }).Should().Be(0L);
        }
    }

    [Theory]
    [InlineData(AuctionTab.Search)]
    [InlineData(AuctionTab.Mine)]
    [InlineData(AuctionTab.Claims)]
    public void AuctionWindow_AllocatesNothing_WithAPointerOnARow(AuctionTab tab)
    {
        this.PutInBag(0, StarterGameCatalog.IronSword, upgradeLevel: 2);
        AuctionEntry entry = new(9UL, 500L, 3_600, "Ann", false, new ItemSlot(StarterGameCatalog.IronSword, 1, UpgradeLevel: 4));
        AuctionContents contents = new(new AuctionTerms(2, 5, 1L, 1L, 100_000_000L, 10), 0, 1, [entry], [entry], [entry]);
        AuctionViewState view = new() { Tab = tab, SellSlot = 0, SellFee = 2L, SellTax = 5L, SellProceeds = 95L };
        view.Price.SetText("100");
        AuctionModalWidget widget = new(new HudSurface(new HudUiState(), PlayerFiles.InMemory(), null!), _world, _world);
        using GameFontSet fonts = new(_font);
        AuctionLayout layout = AuctionLayout.For(Width, Height);
        Vector2 pointer = (tab == AuctionTab.Claims ? layout.Claim(0) : tab == AuctionTab.Mine ? layout.Mine(0) : layout.Found(0)).Center;

        this.Allocated(() =>
        {
            HudWindowFrame frame = new(
                null, _sprites, _geometry, _skin, fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, pointer, 0f, 1f);
            widget.Render(in frame, contents, view, pointerDown: false);
        }).Should().Be(0L);
    }

    [Fact]
    public void FestivalShop_AllocatesNothing_WithAPointerOnGoods()
    {
        using SeasonChangedEvent christmas = new() { Season = SeasonKind.Christmas };
        SeasonSession season = _world.Parts.Services.Season;
        season.OnStatus(christmas);
        FestivalShopWidget widget = new(season, _world, new ItemCardFactory(_world, _world));
        using GameFontSet fonts = new(_font);
        int rows = FestivalCatalog.Embedded.Get(SeasonKind.Christmas)!.Offers.Length;
        RectangleF panel = FestivalWindowLayout.Panel(Width, Height, rows);
        Vector2 pointer = FestivalWindowLayout.Row(in panel, 0).Center;

        this.Allocated(() =>
        {
            HudWindowFrame frame = new(
                null, _sprites, _geometry, _skin, fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, pointer, 0f, 1f);
            widget.Render(in frame, pointerDown: false, visit: 1);
        }).Should().Be(0L);
    }

    [Theory]
    [InlineData(MailTab.Inbox)]
    [InlineData(MailTab.Write)]
    public void MailWindow_AllocatesNothing_WithAPointerOnAnItem(MailTab tab)
    {
        this.PutInBag(0, StarterGameCatalog.IronSword, upgradeLevel: 2);
        ItemSlot item = new(StarterGameCatalog.IronSword, 1, UpgradeLevel: 4);
        MailContents contents = new(0, 1, [new MailEntry(3UL, false, false, "Ann", "A long letter for you.", 250L, 90_000, [item])], 20L, 30L, 2, 100_000L);
        MailViewState view = new() { Tab = tab, Selected = 3UL };
        view.Gold.SetText("10");
        view.Toggle(0, item);
        MailModalWidget widget = new(_world);
        using GameFontSet fonts = new(_font);
        MailLayout layout = MailLayout.For(Width, Height);
        Vector2 pointer = (tab == MailTab.Inbox ? layout.Attachments.SlotRect(0) : layout.Attached.SlotRect(0)).Center;

        this.Allocated(() =>
        {
            HudWindowFrame frame = new(
                null, _sprites, _geometry, _skin, fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, pointer, 0f, 1f);
            widget.Render(in frame, contents, view, pointerDown: false);
        }).Should().Be(0L);
    }

    [Theory]
    [InlineData(SocialTab.Friends, false, SocialGuildBrowserMode.Directory, 350f, 278f)]
    [InlineData(SocialTab.Guild, true, SocialGuildBrowserMode.Directory, 350f, 338f)]
    [InlineData(SocialTab.Guild, true, SocialGuildBrowserMode.Directory, 500f, 200f)] // the banner, its tip open
    [InlineData(SocialTab.Guild, false, SocialGuildBrowserMode.Directory, 350f, 322f)]
    [InlineData(SocialTab.Guild, false, SocialGuildBrowserMode.Create, 350f, 250f)]
    [InlineData(SocialTab.Invites, true, SocialGuildBrowserMode.Directory, 350f, 246f)]
    [InlineData(SocialTab.Blocked, false, SocialGuildBrowserMode.Directory, 350f, 246f)]
    public void SocialWindow_WithARowHovered_AllocatesNothing(SocialTab tab, bool inGuild, SocialGuildBrowserMode mode, float rowX, float rowY)
    {
        this.MeetPeople(inGuild);
        SocialSession social = this._world.Parts.Services.Social;
        SocialModalState state = new(static () => { }) { GuildBrowserMode = mode };
        state.OnOpened(tab);
        SocialModalWidget widget = new(state);
        ChatPanelState chat = new();
        chat.Add(Offer(SystemNoticeKind.FriendInvite, 1U, "Lan"));
        chat.Add(Offer(SystemNoticeKind.GuildInvite, 2U, "Minh", "Rong"));
        _fonts ??= new GameFontSet(_font);

        this.Allocated(() =>
        {
            widget.Update(social, chat, "Me", 0.016f, null, 5_000L);
            _sprites.Begin(DepthSortMode.Immediate);
            widget.DrawSkin(_sprites, _skin, Width, Height, new Vector2(rowX, rowY), chat, 5_000L);
            _sprites.End();
            _geometry.Begin(Matrix4x4.Identity);
            widget.DrawGeometry(_geometry, Width, Height, chat);
            _geometry.End();
            _sprites.Begin(DepthSortMode.Immediate);
            widget.DrawText(_sprites, _skin, _fonts, Width, Height, chat);
            _sprites.End();
        }).Should().Be(0L);
    }

    [Fact]
    public void Inventory_WithAnItemHovered_AllocatesNothing()
    {
        this.PutInBag(9, StarterGameCatalog.IronSword, upgradeLevel: 3);
        HudUiState state = new();
        using HudOverlayRenderer hud = new(_world, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), state);
        InventoryModalWidget widget = hud.InventoryTab.Widget;
        PlayerModalLayout layout = InventoryModalLayout.Compute(Width, Height, showCreativeCatalog: false);
        RectangleF slot = InventoryModalLayout.GetSlotRect(in layout, 9);
        Vector2 mouse = new(slot.X + (slot.Width * 0.5f), slot.Y + (slot.Height * 0.5f));
        HudWindowFrame frame = this.WindowFrame(mouse);

        this.Allocated(() =>
        {
            _sprites.Begin(DepthSortMode.Immediate);
            widget.DrawSkin(_sprites, _skin, _world, _world, _world, Width, Height, mouse);
            _sprites.End();
            _geometry.Begin(Matrix4x4.Identity);
            int hovered = widget.DrawGeometry(_geometry, _world, _world, null, Width, Height, mouse, 1f, GraphicsQuality.High);
            _geometry.End();
            _sprites.Begin(DepthSortMode.Immediate);
            widget.DrawText(_sprites, _skin, _fonts!, _world, _world, _world, _world, Width, Height, mouse);
            _sprites.End();
            widget.DrawCard(in frame, hovered);
        }).Should().Be(0L);
        widget.PointerCards.Slot.Bounds.Width.Should().BeGreaterThan(0f, "the card of the hovered item was drawn");
    }

    [Theory]
    [InlineData("")]
    [InlineData("iron ")]
    public void CreativeCatalog_WithAnItemHovered_AllocatesNothing(string search)
    {
        HudUiState state = new() { IsCreativeMode = true };
        CreativeCatalogState catalog = new();
        catalog.SearchInput.SetText(search);
        CreativeCatalogPanel panel = new(catalog);
        CatalogPointerCard card = new(panel, _world, new ItemCardFactory(_world, _world));
        PlayerModalLayout layout = InventoryModalLayout.Compute(Width, Height, showCreativeCatalog: true);
        RectangleF cell = CreativeCatalogLayout.GetGridSlotRect(in layout, 2);
        Vector2 mouse = new(cell.X + (cell.Width * 0.5f), cell.Y + (cell.Height * 0.5f));
        HudWindowFrame frame = this.WindowFrame(mouse);

        this.Allocated(() =>
        {
            _sprites.Begin(DepthSortMode.Immediate);
            panel.DrawSkin(_sprites, _skin, _world, in layout, mouse);
            _sprites.End();
            _geometry.Begin(Matrix4x4.Identity);
            panel.DrawGeometry(_geometry, _world, null, in layout, 1f, GraphicsQuality.High);
            _geometry.End();
            _sprites.Begin(DepthSortMode.Immediate);
            panel.DrawText(_sprites, _skin, _fonts!, in layout);
            _sprites.End();
            card.Draw(in frame, in layout);
        }).Should().Be(0L);
    }

    private HudWindowFrame WindowFrame(Vector2 mouse)
    {
        _fonts ??= new GameFontSet(_font);
        return new HudWindowFrame(
            null, _sprites, _geometry, _skin, _fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, mouse, AnimTime: 5f, TransitionAlpha: 1f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CharacterSheetQuestions_AllocateNothing(bool respec)
    {
        _fonts ??= new GameFontSet(_font);
        AttributeQuestion attribute = new(_world);
        RespecQuestion reset = new(_world, _world);
        if (respec)
        {
            this._world.Parts.Core.Local.Growth.Progression.AddAttribute(PrimaryAttributeId.Attack, 3U);
            reset.Open(now: 0.0);
        }
        else
        {
            attribute.Open(PrimaryAttributeId.MaxHealth, now: 0.0);
        }

        this.Allocated(() =>
        {
            HudWindowFrame frame = this.Frame(default);
            attribute.Draw(in frame, pointerDown: false);
            reset.Draw(in frame, pointerDown: false);
        }).Should().Be(0L);
        (respec ? reset.IsOpen : attribute.Attribute.HasValue).Should().BeTrue("the question was drawn");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SkillWindows_WithAHoveredSkill_AllocateNothing(bool master)
    {
        _fonts ??= new GameFontSet(_font);
        ClassSkillsModalWidget skills = new(_world, _world);
        SkillMasterModalWidget trainer = new(_world, _world);
        RectangleF card = SkillWindowLayout.For(Width, Height, strip: !master).SkillCell(passive: false, 0);
        SkillMomentStyle style = new(ReduceMotion: false, ReduceFlashes: false, Rings: true);
        Vector2 mouse = new(card.X + 8f, card.Y + 8f);

        this.Allocated(() =>
        {
            HudWindowFrame frame = this.Frame(mouse);
            if (master)
            {
                trainer.Render(in frame, pointerDown: false, in style);
            }
            else
            {
                skills.Render(in frame, pointerDown: false, in style);
            }
        }).Should().Be(0L);
    }

    [Theory]
    [InlineData(StructureCategory.Wall)]
    [InlineData(StructureCategory.Furniture)]
    public void BuildPalette_WithAHoveredPiece_AllocatesNothing(StructureCategory category)
    {
        _fonts ??= new GameFontSet(_font);
        BuildPaletteWidget palette = new();
        BuildPaletteState state = new() { IsOpen = true };
        state.SelectCategory(category);
        RectangleF panel = BuildPaletteWidget.ComputePanelBounds(Width, Height);
        RectangleF card = BuildPaletteLayout.GetCardRect(in panel, 0);
        Vector2 mouse = new(card.X + 8f, card.Y + 8f);

        this.Allocated(() =>
        {
            _sprites.Begin(DepthSortMode.Immediate);
            palette.DrawSkin(_sprites, _skin, _world, _world, state, Width, Height, mouse, freeBuild: false);
            _sprites.End();
            _geometry.Begin(Matrix4x4.Identity);
            palette.DrawGeometry(_geometry, null, state, Width, Height);
            _geometry.End();
            _sprites.Begin(DepthSortMode.Immediate);
            palette.DrawText(_sprites, _fonts.Ui, _world, state, Width, Height);
            _sprites.End();
        }).Should().Be(0L);
    }

    private static ChatLine Offer(SystemNoticeKind kind, uint id, params string[] args) =>
        new() { Channel = ChatChannel.System, NoticeKind = kind, NoticeId = id, Args = args };

    private void PutInBag(int slot, uint itemId, byte upgradeLevel = 0)
    {
        using InventorySlotChangedEvent change = new() { Slot = new ItemSlotWire { SlotIndex = (ushort)slot, Stack = new ItemStackWire { ItemId = (ushort)itemId, Quantity = 1, Durability = 10f, UpgradeLevel = upgradeLevel } } };
        this._world.Parts.Carried.Inventory.OnSlotChanged(change);
    }

    // Friends, members, applications, blocked names and directory entries, online and long gone.
    private void MeetPeople(bool inGuild)
    {
        SocialSession social = this._world.Parts.Services.Social;
        long then = DateTimeOffset.UtcNow.AddDays(-3).ToUnixTimeSeconds();
        using FriendListChangedEvent friends = new()
        {
            Friends =
            [
                new FriendWire { Name = "Lan", IsOnline = true, Power = 14_000UL, ClassId = (HeroArchetypeClass)1 },
                new FriendWire { Name = "Minh", Power = 900UL, ClassId = (HeroArchetypeClass)255, LastOnlineAtUnixMs = then * 1000L },
            ],
        };
        social.OnFriendListChangedEvent(friends);
        using BlockedListChangedEvent blocked = new() { Names = ["Zara", "Adam"] };
        social.OnBlockedListChangedEvent(blocked);
        using ListGuildsReply directory = new()
        {
            TotalGuilds = 2,
            TotalAllGuilds = 2,
            Guilds =
            [
                new GuildListingWire
                {
                    Rank = 1, Name = "Dragons", Tag = "DR", LeaderName = "Ann", MemberCount = 12, OnlineCount = 5, MaxMembers = 50,
                    TotalPower = 420_000UL, AveragePower = 35_000UL, CreatedAtUnixMs = then * 1000L, Notice = "Welcome",
                },
                new GuildListingWire
                {
                    Rank = 2, Name = "Herons", Tag = "HE", LeaderName = "Bob", MemberCount = 50, MaxMembers = 50,
                    TotalPower = 9_000UL, AveragePower = 180UL, CreatedAtUnixMs = then * 1000L, Notice = string.Empty,
                },
            ],
            AppliedGuildTags = ["HE"],
        };
        social.OnListGuildsReply(directory);
        if (!inGuild)
        {
            return;
        }

        using GuildChangedEvent info = new()
        {
            Name = "Knights",
            Tag = "KN",
            MyRank = GuildRank.Leader,
            Members =
            [
                new GuildMemberWire { Name = "Me", Rank = GuildRank.Leader, IsOnline = true, Power = 20_000UL, ClassId = (HeroArchetypeClass)1 },
                new GuildMemberWire { Name = "Cid", Rank = GuildRank.Member, Power = 700UL, ClassId = (HeroArchetypeClass)2, LastOnlineAtUnixMs = then * 1000L },
            ],
            CreatedAtUnixMs = then * 1000L,
            Notice = "Meet at dusk",
            LeaderboardRank = 3,
            TotalPower = 20_700UL,
        };
        social.OnGuildChangedEvent(info);
        using GuildApplicationsChangedEvent applications = new()
        {
            Applicants = [new GuildApplicantWire { Name = "Dax", Power = 22_000UL, ClassId = (HeroArchetypeClass)1, IsOnline = true, AppliedAtUnixMs = then * 1000L }],
        };
        social.OnGuildApplicationsChangedEvent(applications);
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
        List<UiTextLine> lines = [];
        _codex.Compendium.Detail.CopyLines(lines);
        return string.Join('\n', lines.ConvertAll(static line => line.Text));
    }

    private void Put(int slot, uint itemId, int count)
    {
        using InventorySlotChangedEvent change = new() { Slot = new ItemSlotWire { SlotIndex = (ushort)slot, Stack = new ItemStackWire { ItemId = (ushort)itemId, Quantity = count } } };
        this._world.Parts.Carried.Inventory.OnSlotChanged(change);
    }

    private Vector2? _wheelPointer;

    private void DrawWheel()
    {
        HudWindowFrame frame = new(
            null, _sprites, _geometry, _skin, _fonts ??= new GameFontSet(_font), Matrix4x4.Identity, Matrix4x4.Identity,
            Width, Height, _wheelPointer, 0f, 1f);
        _wheel.Render(in frame, pointerDown: false);
    }

    private void DrawForge() => this.DrawForge(null);

    private ForgeFrame ForgeFrameOf(in HudWindowFrame window) =>
        _forge.Frame(in window, pointerDown: false, reduceFlashes: false, GraphicsQuality.Medium);

    private void DrawForge(Vector2? mouse)
    {
        ForgeFrame frame = this.ForgeFrameOf(this.WindowFrame(mouse ?? new Vector2(-1f, -1f)));
        _sprites.Begin(DepthSortMode.Immediate);
        _forge.DrawSkin(in frame);
        _sprites.End();
        _geometry.Begin(Matrix4x4.Identity);
        _forge.DrawGeometry(in frame);
        _geometry.End();
        _sprites.Begin(DepthSortMode.Immediate);
        _forge.DrawText(in frame);
        _sprites.End();
    }

    private void DrawCrafting(Vector2 mouse)
    {
        _fonts ??= new GameFontSet(_font);
        _sprites.Begin(DepthSortMode.Immediate);
        _crafting.DrawSkin(_sprites, _skin, Width, Height, mouse);
        _sprites.End();
        _geometry.Begin(Matrix4x4.Identity);
        _crafting.DrawGeometry(_geometry, null, Width, Height);
        _geometry.End();
        _sprites.Begin(DepthSortMode.Immediate);
        _crafting.DrawText(_sprites, _skin, _fonts, Width, Height, mouse);
        _sprites.End();
        _crafting.DrawCard(this.Frame(mouse));
        _crafting.DrawCard(this.Frame(mouse, CardShown));
    }

    private HudWindowFrame Frame(Vector2 mouse, float time = 0f) =>
        new(null, _sprites, _geometry, _skin, _fonts!, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, mouse, time, 1f);

    // Every monster killed often enough for its whole page, and every item found.
    private void Discover(uint killed = 100U)
    {
        CodexSession codex = this._world.Parts.Services.Codex;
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

        using CodexChangedEvent status = new()
        {
            Kills = [.. species.Zip(kills, static (id, count) => new CodexKillWire { ArchetypeId = id, Kills = count })],
            DiscoveredItemIds = items,
        };
        codex.OnStatus(status);
    }

    // What 50 frames allocate once the window is in steady state.
    private long Allocated(Action frame) => AllocationProbe.Measure(50, warmupIterations: 50, _ => frame()).Bytes;

    private void DrawCodex(CodexModalState state) =>
        _codex.Render(new HudWindowFrame(null, _sprites, _geometry, _skin, _fonts ??= new GameFontSet(_font), Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, null, 0f, 1f), state, pointerDown: false);

    private void DrawSheet()
    {
        _fonts ??= new GameFontSet(_font);
        HudWindowFrame frame = this.Frame(default);
        _sheet.Render(in frame, pointerDown: false);
    }

    private GameFontSet? _fonts;
}
