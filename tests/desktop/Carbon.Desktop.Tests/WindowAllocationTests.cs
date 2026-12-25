// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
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
using Carbon.Items.Containers;
using System.Collections.Generic;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Desktop.Networking.Codex;
using Carbon.Creatures.Definitions;
using Carbon.Contracts.Items.S2C;
using System.Reflection;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.S2C;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Hud.Trade;
using Carbon.Desktop.Networking.Social;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.Travel;
using Carbon.Contracts.Maps.S2C;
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
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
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
    public void WorldMap_AHoveredPinRow_AllocatesNothing()
    {
        _world.ReplicatedWorld.ChunkWorld = new ChunkWorld2D(new ProceduralWorldGenerator(9001UL), 32);
        ExploredMapArchive archive = new();
        _ = archive.AddPin(30f, 30f, MapPinIconKind.Home, "Camp");
        MapPinEntry pin = archive.AddPin(-20f, 12f, MapPinIconKind.Treasure, "A long name that the row cuts")!;
        archive.RecordDeathMarker(new Vector2(64f, 64f), 16f);
        WorldMapUiState state = new() { ShowLegend = true };
        state.SelectPin(pin);
        WorldMapLayout layout = WorldMapLayout.Compute(Width, Height);
        WorldMapSidePanel.For(in layout, archive, state).List.TryGetRect(1, out RectangleF row).Should().BeTrue();
        Matrix4x4 projection = Matrix4x4.CreateOrthographicOffCenter(0f, Width, Height, 0f, -1f, 1f);
        GameFontSet fonts = _fonts ??= new GameFontSet(_font);
        using WorldMapModalWidget map = new(_device);

        this.Allocated(() => map.Render(_sprites, _geometry, projection, _skin, fonts, _world, archive, state, Width, Height, row.Center))
            .Should().Be(0L);
    }

    [Fact]
    public void Waystone_AHoveredRow_AllocatesNothing()
    {
        HudUiState state = new();
        state.OpenWaystone(12, 12);
        using (WaystoneList list = WaystoneSample.List(WaystoneWindowLayout.Rows + 1))
        {
            _world.Travel.OnWaystoneList(list);
        }

        WaystoneModalWidget widget = new();
        Matrix4x4 projection = Matrix4x4.CreateOrthographicOffCenter(0f, Width, Height, 0f, -1f, 1f);
        RectangleF panel = WaystoneWindowLayout.Panel(Width, Height);
        Vector2 over = WaystoneWindowLayout.Row(in panel, 1).Center;

        this.Allocated(() => widget.Render(_sprites, _geometry, _skin, _font, projection, _world, "overworld", state, Width, Height, over, false))
            .Should().Be(0L);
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

    [Fact]
    public void TradeWindow_WithStockBagCartAndSale_AllocatesNothing()
    {
        uint sword = StarterGameCatalog.IronSword;
        uint pickaxe = StarterGameCatalog.StonePickaxe;
        TraderView trader = new(
            1UL, TraderKind.Blacksmith, 0L, DateTimeOffset.MaxValue,
            [(ushort)sword, (ushort)pickaxe], [1_500, 40], [3, 3], [3, 0],
            [(ushort)sword], [700], CanRepair: true);
        this.PutInBag(0, sword, upgradeLevel: 2);
        this.PutInBag(1, sword);
        TradeBasket basket = new();
        basket.AddFromStock(0, trader, 2).Should().BeTrue();
        ItemSlot[] bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _world.CopyInventorySlots(bag);
        basket.AddFromBag(0, bag[0], trader, wholeStack: true).Should().BeTrue();
        TradeModalWidget widget = new();
        _world.Items.GetDisplayName(sword).Should().Be("Iron Sword", "the window draws the synced names");

        this.Allocated(() => widget.Render(
            _sprites, _geometry, _skin, _font, null, Matrix4x4.Identity, _world, _world, trader, basket, -1, Width, Height, null)).Should().Be(0L);
    }

    [Theory]
    [InlineData(SocialTab.Friends, false, SocialGuildBrowserMode.Directory, 350f, 278f)]
    [InlineData(SocialTab.Guild, true, SocialGuildBrowserMode.Directory, 350f, 338f)]
    [InlineData(SocialTab.Guild, false, SocialGuildBrowserMode.Directory, 350f, 322f)]
    [InlineData(SocialTab.Guild, false, SocialGuildBrowserMode.Create, 350f, 250f)]
    [InlineData(SocialTab.Invites, true, SocialGuildBrowserMode.Directory, 350f, 246f)]
    [InlineData(SocialTab.Blocked, false, SocialGuildBrowserMode.Directory, 350f, 246f)]
    public void SocialWindow_WithARowHovered_AllocatesNothing(SocialTab tab, bool inGuild, SocialGuildBrowserMode mode, float rowX, float rowY)
    {
        this.MeetPeople(inGuild);
        SocialSession social = this.Private<SocialSession>("_social");
        SocialModalState state = new() { GuildBrowserMode = mode };
        state.Open(tab);
        SocialModalWidget widget = new(state);
        ChatPanelState chat = new();
        chat.Add(Offer(SystemNoticeKind.FriendInvite, 1U, "Lan"));
        chat.Add(Offer(SystemNoticeKind.GuildInvite, 2U, "Minh", "Rong"));
        _fonts ??= new GameFontSet(_font);

        this.Allocated(() =>
        {
            widget.Update(social, "Me", 0.016f, null, 5_000L);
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
        InventoryModalWidget widget = new(state);
        PlayerModalLayout layout = InventoryModalLayout.Compute(Width, Height, showCreativeCatalog: false);
        RectangleF slot = InventoryModalLayout.GetSlotRect(in layout, 9);
        Vector2 mouse = new(slot.X + (slot.Width * 0.5f), slot.Y + (slot.Height * 0.5f));
        HudWindowFrame frame = this.WindowFrame(mouse);

        this.Allocated(() =>
        {
            _sprites.Begin(DepthSortMode.Immediate);
            widget.DrawSkin(_sprites, _skin, _world, Width, Height, mouse);
            _sprites.End();
            _geometry.Begin(Matrix4x4.Identity);
            int hovered = widget.DrawGeometry(_geometry, _world, null, Width, Height, mouse, 1f, GraphicsQuality.High, _font);
            _geometry.End();
            _sprites.Begin(DepthSortMode.Immediate);
            widget.DrawText(_sprites, _skin, _fonts!, _world, Width, Height, mouse);
            _sprites.End();
            widget.DrawCard(in frame, hovered);
        }).Should().Be(0L);
    }

    [Fact]
    public void CreativeCatalog_WithAnItemHovered_AllocatesNothing()
    {
        HudUiState state = new() { IsCreativeMode = true };
        CreativeCatalogPanel panel = new(state);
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
            _ = panel.DrawGeometry(_geometry, _world, null, in layout, 1f, GraphicsQuality.High);
            _geometry.End();
            _sprites.Begin(DepthSortMode.Immediate);
            panel.DrawText(_sprites, _skin, _font, _font, in layout, UiPalette.TextOutline);
            _sprites.End();
            panel.DrawCard(in frame, in layout);
        }).Should().Be(0L);
    }

    private HudWindowFrame WindowFrame(Vector2 mouse)
    {
        _fonts ??= new GameFontSet(_font);
        return new HudWindowFrame(
            _world, null, _sprites, _geometry, _skin, _fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, mouse, AnimTime: 5f, TransitionAlpha: 1f);
    }

    [Fact]
    public void AttributeQuestion_AllocatesNothing()
    {
        _sheet.OpenUpgradePopup(PrimaryAttributeId.MaxHealth);
        _fonts ??= new GameFontSet(_font);

        this.Allocated(() => _sheet.DrawTopOverlay(_sprites, _geometry, _skin, _fonts, Matrix4x4.Identity, _world, Width, Height, null))
            .Should().Be(0L);
        _sheet.UpgradePopupAttribute.Should().NotBeNull("the question was drawn");
    }

    private static ChatLine Offer(SystemNoticeKind kind, uint id, params string[] args) =>
        new() { Channel = ChatChannel.System, NoticeKind = kind, NoticeId = id, Args = args };

    private void PutInBag(int slot, uint itemId, byte upgradeLevel = 0)
    {
        using InventorySlotChanged change = new() { SlotIndex = (ushort)slot, ItemId = (ushort)itemId, Count = 1, Durability = 10f, UpgradeLevel = upgradeLevel };
        this.Private<InventorySession>("_inventory").OnSlotChanged(change);
    }

    // Friends, members, applications, blocked names and directory entries, online and long gone.
    private void MeetPeople(bool inGuild)
    {
        SocialSession social = this.Private<SocialSession>("_social");
        long then = DateTimeOffset.UtcNow.AddDays(-3).ToUnixTimeSeconds();
        using FriendList friends = new() { Names = ["Lan", "Minh"], Online = [1, 0], Powers = [14_000UL, 900UL], ClassIds = [1, 255], LastOnlineUnixSeconds = [0L, then] };
        social.OnFriendList(friends);
        using BlockedList blocked = new() { Names = ["Zara", "Adam"] };
        social.OnBlockedList(blocked);
        using GuildDirectorySync directory = new()
        {
            TotalGuilds = 2,
            TotalAllGuilds = 2,
            Ranks = [1, 2],
            Names = ["Dragons", "Herons"],
            Tags = ["DR", "HE"],
            LeaderNames = ["Ann", "Bob"],
            MemberCounts = [12, 50],
            OnlineCounts = [5, 0],
            MaxMembers = [50, 50],
            TotalPowers = [420_000UL, 9_000UL],
            AveragePowers = [35_000UL, 180UL],
            CreatedUnixSeconds = [then, then],
            Notices = ["Welcome", string.Empty],
            AppliedGuildTags = ["HE"],
        };
        social.OnGuildDirectorySync(directory);
        if (!inGuild)
        {
            return;
        }

        using GuildInfo info = new()
        {
            Name = "Knights",
            Tag = "KN",
            MyRank = GuildRank.Leader,
            MemberNames = ["Me", "Cid"],
            MemberRanks = [(byte)GuildRank.Leader, (byte)GuildRank.Member],
            MemberOnline = [1, 0],
            MemberPowers = [20_000UL, 700UL],
            MemberClassIds = [1, 2],
            MemberLastOnlineUnixSeconds = [0L, then],
            CreatedUnixSeconds = then,
            Notice = "Meet at dusk",
            LeaderboardRank = 3,
            TotalPower = 20_700UL,
        };
        social.OnGuildInfo(info);
        using GuildApplicationsSync applications = new()
        {
            ApplicantNames = ["Dax"],
            ApplicantPowers = [22_000UL],
            ApplicantClassIds = [1],
            ApplicantOnline = [1],
            AppliedUnixSeconds = [then],
        };
        social.OnGuildApplicationsSync(applications);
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
        _codex.Render(_sprites, _geometry, _skin, _fonts ??= new GameFontSet(_font), Matrix4x4.Identity, _world, null, state, Width, Height, null, 0f);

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
