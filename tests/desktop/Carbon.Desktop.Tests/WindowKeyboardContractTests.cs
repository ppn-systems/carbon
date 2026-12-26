// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Windows;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.World.Seasons;
using Carbon.Economy.Seasons;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Gameplay.Auction;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Gameplay.PlayerTrade;
using Carbon.Desktop.Gameplay.Repair;
using Carbon.Desktop.Gameplay.Storage;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Holds every <see cref="HudWindow"/> to the keyboard contract of <c>docs/art/hud-ui.md</c>: a new window without a row
/// in <see cref="s_windowKeys"/>, an Escape path or a focusable control fails here.
/// </summary>
public sealed class WindowKeyboardContractTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    // The key that toggles each window; a default frame for windows an NPC, a tile or a player opens.
    private static readonly Dictionary<string, string?> s_windowKeys = new()
    {
        [nameof(SettingsWindow)] = null,
        [nameof(PlayerWindow)] = "inventory",
        [nameof(TradeWindow)] = null,
        [nameof(RepairWindow)] = "repair",
        [nameof(ForgeWindow)] = "forge",
        [nameof(WorldMapWindow)] = "map",
        [nameof(FurnaceWindow)] = null,
        [nameof(ChestWindow)] = null,
        [nameof(BountyBoardWindow)] = null,
        [nameof(CodexWindow)] = "codex",
        [nameof(PetsWindow)] = "pets",
        [nameof(SkillMasterWindow)] = null,
        [nameof(LuckyWheelWindow)] = null,
        [nameof(PlayerTradeWindow)] = null,
        [nameof(SocialWindow)] = "social",
        [nameof(GuildVaultWindow)] = null,
        [nameof(TowerWindow)] = null,
        [nameof(RiftWindow)] = null,
        [nameof(AuctionWindow)] = null,
        [nameof(QuestWindow)] = "quests",
        [nameof(MailWindow)] = null,
        [nameof(FestivalWindow)] = null,
        [nameof(WaystoneWindow)] = null,
    };

    private readonly SubstituteWorldSession _fake = new();
    private readonly HudUiState _state = new();
    private readonly WindowKeyboard _keyboard = new();
    private readonly UiScaleState _uiScale = new(() => null);
    private readonly HudOverlayRenderer _hud;
    private readonly GameplayHotkeyRouter _router;

    public WindowKeyboardContractTests()
    {
        _fake.Inner.Items.Returns(new SyncedItemCatalog());
        _fake.Inner.Monsters.Returns(new SyncedMonsterCatalog());
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state);
        InventoryInputController inventory = new(_fake);
        RepairInteraction repair = new(_fake, _state.Windows, _hud.RepairWindow, new DesktopOptions(), _uiScale);
        _router = new GameplayHotkeyRouter(_fake, _hud, _state, inventory, repair, () =>
        {
            bool open = !_hud.ForgeWindow.IsOpen;
            _hud.State.Windows.CloseAll();
            if (open)
            {
                _hud.State.Windows.Open(_hud.ForgeWindow);
            }
        });
    }

    public static TheoryData<string> Windows()
    {
        TheoryData<string> data = new();
        foreach (string kind in s_windowKeys.Keys)
        {
            data.Add(kind);
        }

        return data;
    }

    public void Dispose()
    {
        _hud.Dispose();
        _uiScale.Dispose();
        ((IAsyncDisposable)_fake).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void Contract_NamesEveryWindow() =>
        s_windowKeys.Keys.Should().BeEquivalentTo(_state.Windows.All.Select(window => window.GetType().Name));

    [Theory]
    [MemberData(nameof(Windows))]
    public void Escape_ClosesTheWindow(string kind)
    {
        this.Open(kind);

        _router.RouteEscape(default(DesktopInputFrame) with { EscapePressed = true });

        _hud.State.Windows.HasOpen.Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void OwnKey_TogglesTheWindow(string kind)
    {
        if (s_windowKeys[kind] is not { } key)
        {
            return;
        }

        _router.RouteToggles(Key(key));
        this.Window(kind).IsOpen.Should().BeTrue();

        _router.RouteToggles(Key(key));
        _hud.State.Windows.HasOpen.Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void AnotherWindowsKey_SwitchesToThatWindow(string kind)
    {
        foreach ((string other, string? key) in s_windowKeys)
        {
            if (other == kind || key is null)
            {
                continue;
            }

            this.Open(kind);

            _router.RouteToggles(Key(key));

            this.Window(other).IsOpen.Should().BeTrue($"the {key} key is pressed over {kind}");
            this.Window(kind).IsOpen.Should().BeFalse($"the {key} key switches away from {kind}");
            _hud.State.Windows.CloseAll();
        }
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void Tab_FocusesAControlAndEnterClicksIt(string kind)
    {
        this.Open(kind);

        DesktopInputFrame tab = this.Apply(default(DesktopInputFrame) with { ChatTabPressed = true, CycleTargetPressed = true });
        DesktopInputFrame enter = this.Apply(default(DesktopInputFrame) with { ConfirmPressed = true });

        tab.CycleTargetPressed.Should().BeFalse("Tab locks a target only when no window is open");
        enter.LeftClickPressed.Should().BeTrue();
        enter.ConfirmPressed.Should().BeFalse();
        _hud.Input.IsPointInActiveModal(enter.MouseScreenPosition, Width, Height).Should().BeTrue("the focused control is inside the window");
    }

    [Fact]
    public void Tab_WalksOnAndShiftTabWalksBack()
    {
        this.Open(nameof(SettingsWindow));
        Vector2 first = this.Focus(backwards: false);
        Vector2 second = this.Focus(backwards: false);

        second.Should().NotBe(first);
        this.Focus(backwards: true).Should().Be(first);
    }

    [Fact]
    public void Enter_WithoutFocus_PressesNothing()
    {
        this.Open(nameof(TradeWindow));

        this.Apply(default(DesktopInputFrame) with { ConfirmPressed = true }).LeftClickPressed.Should().BeFalse();
    }

    [Fact]
    public void TextField_KeepsTabAndEnter()
    {
        this.Open(nameof(SocialWindow));
        _state.Chat.BeginTyping();

        DesktopInputFrame frame = this.Apply(default(DesktopInputFrame) with { ChatTabPressed = true, ConfirmPressed = true });

        frame.ChatTabPressed.Should().BeTrue();
        frame.ConfirmPressed.Should().BeTrue();
        frame.LeftClickPressed.Should().BeFalse();
    }

    [Fact]
    public void Tab_OnTheForgeWindow_ReachesTheSocketTab()
    {
        this.Open(nameof(ForgeWindow));
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        RectangleF socketTab = ForgeAnvilLayout.GetTabRect(ox, oy, 2);

        bool reached = false;
        for (int i = 0; i < 24 && !reached; i++)
        {
            _ = this.Focus(backwards: false);
            reached = _hud.Input.FocusedRect == socketTab;
        }

        reached.Should().BeTrue("every tab of the window takes keyboard focus");
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 5)]
    public void RightClick_InTheGuildVault_DepositsOneOrHalfOfTheBagStack(bool shift, int quantity)
    {
        GuildVaultInteraction interaction = new(_fake, _hud);
        ISocialSession social = Substitute.For<ISocialSession>();
        _fake.Social = social;
        _fake.Inventory[0] = new ItemSlot(StarterGameCatalog.IronSword, 9);
        _hud.GuildVaultWindow.Show(new GuildVaultContents(1, 54, 0L, 0L, 100L, 1, new ItemSlot[54], []));
        RectangleF cell = GuildVaultLayout.For(Width, Height).Bag.SlotRect(0);
        Vector2 mouse = new(cell.X + (cell.Width * 0.5f), cell.Y + (cell.Height * 0.5f));

        interaction.HandleWindowInput(
            default(DesktopInputFrame) with { MouseScreenPosition = mouse, RightClickPressed = true, ShiftHeld = shift }, Width, Height);

        social.Vault.Received(1).TryDeposit(byte.MaxValue, 0, (ushort)StarterGameCatalog.IronSword, (ushort)quantity);
    }

    [Fact]
    public void ALockedVaultRoom_TakesNoItem()
    {
        GuildVaultInteraction interaction = new(_fake, _hud);
        ISocialSession social = Substitute.For<ISocialSession>();
        _fake.Social = social;
        _fake.Inventory[0] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        _hud.GuildVaultWindow.Show(new GuildVaultContents(1, 18, 0L, 0L, 100L, 1, new ItemSlot[54], []));
        GuildVaultLayout layout = GuildVaultLayout.For(Width, Height);
        Vector2 from = layout.Bag.SlotRect(0).Center;

        void DragTo(int room)
        {
            Vector2 to = layout.Rooms.SlotRect(room).Center;
            interaction.HandleWindowInput(
                default(DesktopInputFrame) with { MouseScreenPosition = from, LeftClickPressed = true, LeftMouseDown = true }, Width, Height);
            interaction.HandleWindowInput(default(DesktopInputFrame) with { MouseScreenPosition = to, LeftMouseDown = true }, Width, Height);
            interaction.HandleWindowInput(default(DesktopInputFrame) with { MouseScreenPosition = to }, Width, Height);
        }

        DragTo(30);
        _ = social.Vault.DidNotReceiveWithAnyArgs().TryDeposit(default, default, default, default);

        // The same drag onto an owned room deposits, so the refusal above is the lock's.
        DragTo(5);
        _ = social.Vault.Received(1).TryDeposit(5, 0, (ushort)StarterGameCatalog.IronSword);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 5)]
    public void Enter_InTheFestivalShop_AsksForOneAndWithShiftForFive(bool shift, int quantity)
    {
        _fake.Season = new SeasonView(SeasonKind.Christmas, 0L, null);
        _hud.FestivalWindow.Open(7UL);
        ushort item = (ushort)FestivalCatalog.Embedded.Get(SeasonKind.Christmas)!.Offers[0].ItemId;

        // Tab to the first buy button and press Enter, Shift held or not.
        _ = this.Apply(default(DesktopInputFrame) with { ChatTabPressed = true });
        for (int frame = 0; frame < 3; frame++)
        {
            DesktopInputFrame input = this.Apply(default(DesktopInputFrame) with { ConfirmPressed = frame == 0, ShiftHeld = shift });
            _ = _hud.Input.RouteWindowClick(
                _fake,
                _fake,
                Substitute.For<Carbon.Desktop.Abstractions.World.Trading.ITraderSession>(),
                Substitute.For<Carbon.Desktop.Abstractions.Social.ISocialSession>(),
                input.MouseScreenPosition,
                input.LeftClickPressed,
                Width,
                Height,
                input.ShiftHeld);
        }

        _fake.SeasonExchanges.Should().Equal((7UL, item, (ushort)quantity));
    }

    [Fact]
    public void Enter_InTheGuildVault_MovesNothing()
    {
        IWorldSession session = QuietWorld.For<IWorldSession>();
        GuildVaultInteraction interaction = new(session, _hud);
        ItemSlot[] slots = new ItemSlot[54];
        slots[0] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        GuildVaultContents vault = new(1, 54, 0L, 0L, 100L, 1, slots, []);
        _hud.GuildVaultWindow.Show(vault);

        // Tab to each control in turn and press Enter, with the pointer resting outside the window.
        int pressed = 0;
        for (int i = 0; i < 12; i++)
        {
            if (_hud.GuildVaultWindow.Content is null)
            {
                _hud.GuildVaultWindow.Show(vault);
            }

            for (int tab = 0; tab <= i; tab++)
            {
                _ = this.Apply(default(DesktopInputFrame) with { ChatTabPressed = true });
            }

            for (int frame = 0; frame < 3; frame++)
            {
                DesktopInputFrame input = this.Apply(default(DesktopInputFrame) with { ConfirmPressed = frame == 0 });
                pressed += input.LeftClickPressed ? 1 : 0;
                interaction.HandleWindowInput(input, Width, Height);
            }
        }

        pressed.Should().Be(12);
        session.Social.Vault.DidNotReceiveWithAnyArgs().TryDeposit(default, default, default);
        session.Social.Vault.DidNotReceiveWithAnyArgs().TryWithdraw(default, default, default);
    }

    [Fact]
    public void Enter_InPlayerTrade_OffersTheFocusedStackOnceAndConfirmsNothing()
    {
        OfferRecorder trade = new();
        _fake.Inner.PlayerTrade.Returns(trade);
        PlayerTradeInteraction interaction = new(_fake, _hud, new DesktopOptions());
        _fake.Inventory[0] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        _hud.PlayerTradeWindow.Show(new PlayerTradeView(1u, PlayerTradePhase.Open, 2UL, "Partner", 0u, DateTimeOffset.UnixEpoch, false, false, false, false, 0L, 0L, [], []));

        // Tab once, to the first bag cell, and press Enter with the pointer resting outside the window.
        _ = this.Apply(default(DesktopInputFrame) with { ChatTabPressed = true });
        for (int frame = 0; frame < 3; frame++)
        {
            DesktopInputFrame input = this.Apply(default(DesktopInputFrame) with { ConfirmPressed = frame == 0 });
            interaction.HandleWindowInput(input, Width, Height);
        }

        trade.Calls.Should().Equal("offer 0x1");
    }

    // What the scene does with a click while a pointer-only window is open.
    private bool RouteWindowClick(in DesktopInputFrame input) =>
        _hud.Input.RouteWindowClick(_fake, _fake, Substitute.For<Carbon.Desktop.Abstractions.World.Trading.ITraderSession>(), Substitute.For<Carbon.Desktop.Abstractions.Social.ISocialSession>(), input.MouseScreenPosition, input.LeftClickPressed, Width, Height);

    [Fact]
    public void Enter_InTheTower_StartsTheFocusedFloorOnce()
    {
        _fake.Inner.Tower.View.Returns(new TowerView { HasProgress = true, HighestFloor = 5 });
        _hud.TowerWindow.Show(7UL);

        // Tab twice, to the second start button (floor 6), and press Enter with the pointer resting outside the window.
        _ = this.Apply(default(DesktopInputFrame) with { ChatTabPressed = true });
        _ = this.Apply(default(DesktopInputFrame) with { ChatTabPressed = true });
        for (int frame = 0; frame < 3; frame++)
        {
            DesktopInputFrame input = this.Apply(default(DesktopInputFrame) with { ConfirmPressed = frame == 0 });
            if (input.LeftClickPressed)
            {
                _ = this.RouteWindowClick(in input);
            }
        }

        _fake.Inner.Tower.Received(1).TrySend(TowerAction.Enter, 7UL, 6);
    }

    [Fact]
    public void Enter_InARiftOffer_AgreesOnce()
    {
        _fake.Inner.Rift.View.Returns(new RiftView { Phase = RiftPhase.Offer, Tier = 1, MaxTier = 1, MemberCount = 2, SelfIndex = 1, AgreedMask = 0b01 });
        _hud.RiftWindow.Show(0UL);

        // Tab once, to Agree, and press Enter with the pointer resting outside the window.
        _ = this.Apply(default(DesktopInputFrame) with { ChatTabPressed = true });
        for (int frame = 0; frame < 3; frame++)
        {
            DesktopInputFrame input = this.Apply(default(DesktopInputFrame) with { ConfirmPressed = frame == 0 });
            if (input.LeftClickPressed)
            {
                _ = this.RouteWindowClick(in input);
            }
        }

        _fake.Inner.Rift.Received(1).TrySend(RiftAction.Agree, 0UL, 0);
    }

    [Fact]
    public void Enter_InTheAuction_BuysOnlyAfterTheConfirmStep()
    {
        IAuctionSession auction = Substitute.For<IAuctionSession>();
        _fake.Inner.Auction.Returns(auction);
        _fake.Inner.LocalPlayerGold.Returns(50L);
        ManualClock clock = new();
        AuctionInteraction interaction = new(_fake, _hud, clock);
        _hud.AuctionWindow.Show(new AuctionContents(
            new AuctionTerms(5, 2, 1L, 1L, 100_000_000L, 10), 0, 1,
            [new AuctionEntry(9UL, 50L, 60, "Seller", false, new ItemSlot(StarterGameCatalog.IronSword, 1))], [], []));

        // Tab to the buy button: three tabs and four filters come before it.
        for (int i = 0; i < 8; i++)
        {
            _ = this.Apply(default(DesktopInputFrame) with { ChatTabPressed = true });
        }

        this.PressEnter(interaction);
        auction.DidNotReceiveWithAnyArgs().TryBuy(default, default);

        clock.Advance(TimeSpan.FromSeconds(0.5));
        this.PressEnter(interaction);
        auction.Received(1).TryBuy(9UL, 50L);
    }

    [Theory]
    [InlineData(PlayerModalTab.Character)]
    [InlineData(PlayerModalTab.Skills)]
    public void Tab_ReachesTheCloseButtonOfACharacterPage(PlayerModalTab tab)
    {
        _hud.PlayerWindow.ActiveTab = tab;
        _hud.State.Windows.Open(_hud.PlayerWindow);
        PlayerModalLayout layout = tab == PlayerModalTab.Character
            ? PlayerModalTabs.ComputeCompactLayout(Width, Height)
            : PlayerModalTabs.ComputeSkillsLayout(Width, Height);
        RectangleF close = UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout), layout.Scale);

        // Backwards from nothing lands on the last control, which is the close button.
        _hud.Input.MoveFocus(_fake, backwards: true, Width, Height);

        _hud.Input.FocusedRect.Should().Be(close);
    }

    [Theory]
    [InlineData(SocialConfirmKind.RemoveFriend, false)]
    [InlineData(SocialConfirmKind.DisbandGuild, false)]
    [InlineData(SocialConfirmKind.TransferLeader, true)]
    public void SocialDialog_EnterConfirmsOnlyWhatDestroysNothing(SocialConfirmKind kind, bool confirms)
    {
        this.Open(nameof(SocialWindow));
        _hud.SocialWindow.State.OpenConfirm(kind, "Friend");

        HudPointer pointer = new(
            _fake, _fake, Substitute.For<Carbon.Desktop.Abstractions.World.Trading.ITraderSession>(), _fake.Inner.Social, default, Width, Height);
        _hud.Input.DeliverConfirm(in pointer);

        _hud.SocialWindow.State.HasConfirmDialog.Should().Be(!confirms);
    }

    private void PressEnter(AuctionInteraction interaction)
    {
        for (int frame = 0; frame < 3; frame++)
        {
            DesktopInputFrame input = this.Apply(default(DesktopInputFrame) with { ConfirmPressed = frame == 0 });
            interaction.HandleWindowInput(input, Width, Height);
        }
    }

    private static DesktopInputFrame Key(string key)
    {
        DesktopInputFrame frame = default;
        return key switch
        {
            "inventory" => frame with { ToggleInventoryPressed = true },
            "repair" => frame with { ToggleRepairPressed = true },
            "forge" => frame with { ToggleForgePressed = true },
            "map" => frame with { ToggleMinimapPressed = true },
            "codex" => frame with { ToggleCodexPressed = true },
            "pets" => frame with { TogglePetsPressed = true },
            "quests" => frame with { ToggleQuestsPressed = true },
            "social" => frame with { ToggleSocialPressed = true },
            _ => throw new ArgumentOutOfRangeException(nameof(key), key, "no such window key"),
        };
    }

    private DesktopInputFrame Apply(in DesktopInputFrame input) =>
        _keyboard.Apply(in input, _fake, _hud, _state, Width, Height);

    private Vector2 Focus(bool backwards)
    {
        _hud.Input.MoveFocus(_fake, backwards, Width, Height);
        _hud.Input.TryGetFocusPoint(_fake, Width, Height, out Vector2 point).Should().BeTrue();
        return point;
    }

    private HudWindow Window(string name) => _state.Windows.All.Single(window => window.GetType().Name == name);

    private void Open(string kind)
    {
        _hud.State.Windows.CloseAll();
        switch (kind)
        {
            case nameof(SettingsWindow):
                _hud.OpenSettings(SettingsPage.Menu);
                break;
            case nameof(PlayerWindow):
                _hud.PlayerWindow.ActiveTab = PlayerModalTab.Inventory;
                _hud.State.Windows.Open(_hud.PlayerWindow);
                break;
            case nameof(TradeWindow):
                _hud.TradeWindow.Show(new TraderView(1UL, TraderKind.None, 0L, DateTimeOffset.UnixEpoch, [], [], [], [], [], [], CanRepair: false));
                break;
            case nameof(RepairWindow):
                _hud.RepairWindow.Open(RepairVenue.Station);
                break;
            case nameof(ForgeWindow):
                _hud.State.Windows.Open(_hud.ForgeWindow);
                break;
            case nameof(WorldMapWindow):
                _hud.State.Windows.Open(_hud.WorldMapWindow);
                break;
            case nameof(FurnaceWindow):
                _hud.FurnaceWindow.Show(new FurnaceView(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0f, 0f, false, DateTimeOffset.UnixEpoch));
                break;
            case nameof(ChestWindow):
                _hud.ChestWindow.Show(new ChestView(0, 0, 27, new ItemSlot[27]));
                break;
            case nameof(BountyBoardWindow):
                _hud.State.Windows.Open(_hud.BountyBoardWindow);
                break;
            case nameof(CodexWindow):
                _hud.State.Windows.Open(_hud.CodexWindow);
                break;
            case nameof(PetsWindow):
                _hud.State.Windows.Open(_hud.PetsWindow);
                break;
            case nameof(SkillMasterWindow):
                _hud.State.Windows.Open(_hud.SkillMasterWindow);
                break;
            case nameof(LuckyWheelWindow):
                _hud.State.Windows.Open(_hud.LuckyWheelWindow);
                break;
            case nameof(GuildVaultWindow):
                _hud.GuildVaultWindow.Show(new GuildVaultContents(1, 54, 0L, 0L, 100L, 1, new ItemSlot[54], []));
                break;
            case nameof(PlayerTradeWindow):
                _hud.PlayerTradeWindow.Show(new PlayerTradeView(1u, PlayerTradePhase.Open, 2UL, "Partner", 0u, DateTimeOffset.UnixEpoch, false, false, false, false, 0L, 0L, [], []));
                break;
            case nameof(QuestWindow):
                _hud.State.Windows.Open(_hud.QuestWindow);
                break;
            case nameof(TowerWindow):
                _hud.TowerWindow.Show(1UL);
                break;
            case nameof(RiftWindow):
                _hud.RiftWindow.Show(1UL);
                break;
            case nameof(WaystoneWindow):
                _hud.WaystoneWindow.Show("overworld", 1, 2);
                break;
            case nameof(MailWindow):
                _hud.MailWindow.Show(new MailContents(0, 0, [], 20L, 30L, 2, 100_000_000L));
                break;
            case nameof(FestivalWindow):
                _fake.Inner.Season.View.Returns(new SeasonView(SeasonKind.Christmas, 0L, null));
                _fake.Inner.Season.Festivals.Returns(FestivalCatalog.Embedded);
                _hud.FestivalWindow.Open(1UL);
                break;
            case nameof(AuctionWindow):
                _hud.AuctionWindow.Show(new AuctionContents(new AuctionTerms(5, 2, 1L, 1L, 100_000_000L, 10), 0, 0, [], [], []));
                break;
            case nameof(SocialWindow):
                _hud.State.Windows.Open(_hud.SocialWindow);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "add the new window here");
        }

        this.Window(kind).IsOpen.Should().BeTrue();
    }

    // NSubstitute cannot intercept the span TrySetOffer takes.
    private sealed class OfferRecorder : IPlayerTradeSession
    {
        public List<string> Calls { get; } = [];

        public PlayerTradeView? Active => null;

        public IReadOnlyList<PlayerTradeInviteView> Invites => [];

        public (PlayerTradeResult Result, DateTimeOffset At) LastEnd => default;

        public bool TryRequest(ulong targetNetworkId) => this.Record("request");

        public bool TryRespond(ulong requesterNetworkId, bool accept) => this.Record("respond");

        public bool TrySetOffer(PlayerTradeView shown, long gold, ReadOnlySpan<PlayerTradeLine> lines) =>
            this.Record(lines.Length == 1 ? $"offer {lines[0].BagSlot}x{lines[0].Item.Quantity}" : "offer");

        public bool TrySend(PlayerTradeView shown, PlayerTradeAction action) => this.Record(action.ToString());

        private bool Record(string call)
        {
            this.Calls.Add(call);
            return true;
        }
    }
}
