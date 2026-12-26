// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Streaming;
using Carbon.Maps.Generators;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Tests.Fakes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Input;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Tests;

/// <summary>
/// One window is open at a time: the one opened later takes the place of the earlier one, Settings stands above the other, and
/// a view the server sends does not take an open player trade's place. Every ordered pair says which window is drawn, takes
/// the clicks and the wheel and closes on Escape. The names are listed in the order of drawing.
/// </summary>
public sealed class HudModalPriorityTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const string Settings = nameof(SettingsWindow);

    private static readonly string[] s_windows =
    [
        Settings, nameof(PlayerWindow), nameof(SkillMasterWindow), nameof(LuckyWheelWindow), nameof(TowerWindow), nameof(FestivalWindow),
        nameof(QuestWindow), nameof(RiftWindow), nameof(WaystoneWindow), nameof(TradeWindow), nameof(RepairWindow), nameof(FurnaceWindow),
        nameof(ChestWindow), nameof(GuildVaultWindow), nameof(AuctionWindow), nameof(MailWindow), nameof(PlayerTradeWindow),
        nameof(ForgeWindow), nameof(SocialWindow), nameof(BountyBoardWindow), nameof(CodexWindow), nameof(PetsWindow), nameof(WorldMapWindow),
    ];

    // The windows the scene gives no input of its own: the click goes to the window.
    private static readonly string[] s_pointerOnly =
    [
        nameof(SkillMasterWindow), nameof(LuckyWheelWindow), nameof(RiftWindow), nameof(WaystoneWindow), nameof(TowerWindow),
        nameof(PetsWindow), nameof(QuestWindow), nameof(FestivalWindow), nameof(CodexWindow),
    ];

    // The windows that show what the server sends.
    private static readonly string[] s_serverViews =
    [
        nameof(TradeWindow), nameof(FurnaceWindow), nameof(ChestWindow), nameof(GuildVaultWindow), nameof(AuctionWindow), nameof(MailWindow),
    ];

    private readonly HudOverlayRenderer _hud = Renderer();
    private readonly SubstituteWorldSession _session = new();
    private readonly IWorldReadModel _world = QuietWorld.For<IWorldReadModel>();

    private HudWindowRegistry Windows => _hud.State.Windows;

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    public static TheoryData<string> Names() => [.. s_windows];

    public static TheoryData<string, string> Pairs()
    {
        TheoryData<string, string> pairs = new();
        foreach (string first in s_windows)
        {
            foreach (string second in s_windows.Where(name => name != first))
            {
                pairs.Add(first, second);
            }
        }

        return pairs;
    }

    [Fact]
    public void Registry_HoldsTheWindowsInTheOrderTheyAreDrawnIn() =>
        this.Windows.All.Select(window => window.GetType().Name).Should().Equal(s_windows);

    [Theory]
    [MemberData(nameof(Names))]
    public void Open_OneWindow_IsTheCurrentOne(string name)
    {
        Open(_hud, name);

        this.Windows.Current.Should().BeSameAs(Window(_hud, name));
        this.Windows.HasOpen.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void Open_SecondWindow_ReplacesTheFirstUnlessOneHoldsItsPlace(string first, string second)
    {
        Open(_hud, first);
        Open(_hud, second);
        bool both = first == Settings || second == Settings;

        this.Windows.Current.Should().BeSameAs(Window(_hud, Winner(first, second)));
        Window(_hud, second).IsOpen.Should().Be(both || !IsRefused(first, second));
        Window(_hud, first).IsOpen.Should().Be(both || IsRefused(first, second));

        this.Windows.Step(0.01f);

        this.Windows.Displayed.Should().BeSameAs(this.Windows.Current, "the same window is drawn");
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void ClickAndWheel_TwoOpened_AreAnsweredLikeByTheCurrentWindowAlone(string first, string second)
    {
        Open(_hud, first);
        Open(_hud, second);
        using HudOverlayRenderer alone = Renderer();
        Open(alone, Winner(first, second));
        HudWindowInput pointer = Press();
        IWorldSession session = Session();

        _hud.Input.DeliverWheel(session, in pointer, 1).Should().Be(alone.Input.DeliverWheel(session, in pointer, 1));
        _hud.Input.DeliverInput(session, in pointer);
        alone.Input.DeliverInput(session, in pointer);
        _hud.State.Windows.Current?.GetType().Should().Be(alone.State.Windows.Current?.GetType());
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void ClickAndWheel_GoToTheWindowOnTop_AndToNoneUnderIt(string name)
    {
        ProbeWindow probe = this.Windows.Register(new ProbeWindow());
        Open(_hud, name);
        this.Windows.Open(probe);
        HudWindowInput pointer = Press();
        IWorldSession session = Session();

        _hud.Input.DeliverInput(session, in pointer);
        _ = _hud.Input.DeliverWheel(session, in pointer, 1);

        bool underSettings = name == Settings;
        probe.Clicks.Should().Be(underSettings ? 0 : 1);
        probe.Wheels.Should().Be(underSettings ? 0 : 1);
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void Escape_TwoOpened_ClosesOnlyTheCurrentWindow(string first, string second)
    {
        Open(_hud, first);
        Open(_hud, second);
        HudWindow current = this.Windows.Current!;
        List<string> others = [.. s_windows.Where(name => Window(_hud, name).IsOpen && Window(_hud, name) != current)];

        this.Escape();

        current.IsOpen.Should().BeFalse();
        s_windows.Where(name => Window(_hud, name).IsOpen).Should().Equal(others);
    }

    [Fact]
    public void Escape_SocialWithATypedFieldUnderSettings_ClosesSettingsFirst()
    {
        _hud.SocialWindow.Open(SocialTab.Friends);
        _hud.SocialWindow.State.AddFriendInput.IsFocused = true;
        Open(_hud, Settings);

        this.Escape();

        _hud.SettingsWindow.IsOpen.Should().BeFalse();
        _hud.SocialWindow.IsOpen.Should().BeTrue();
        _hud.SocialWindow.State.AddFriendInput.IsFocused.Should().BeTrue("the window under Settings answers nothing");
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void HitTests_TwoOpened_AnswerLikeTheCurrentWindowAlone(string first, string second)
    {
        Open(_hud, first);
        Open(_hud, second);
        string winner = Winner(first, second);
        using HudOverlayRenderer alone = Renderer();
        Open(alone, winner);

        foreach (Vector2 point in Grid())
        {
            _hud.Input.TryHitTestModalCloseButton(point, Width, Height).Should().Be(
                alone.Input.TryHitTestModalCloseButton(point, Width, Height), $"{first}, then {second}, at {point}: {winner} is on top");
            _hud.Input.IsPointInActiveModal(point, Width, Height).Should().Be(
                alone.Input.IsPointInActiveModal(point, Width, Height), $"{first}, then {second}, at {point}: {winner} is on top");
        }
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void DeliverPointerOnly_TwoOpened_GoesToTheCurrentWindow(string first, string second)
    {
        Open(_hud, first);
        Open(_hud, second);

        HudWindowInput press = Press();
        bool taken = _hud.Input.DeliverPointerOnly(Session(), in press);

        taken.Should().Be(s_pointerOnly.Contains(Winner(first, second)));
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void CloseAll_TwoOpened_LeavesNoneOpen(string first, string second)
    {
        Open(_hud, first);
        Open(_hud, second);

        this.Windows.CloseAll();

        this.Windows.HasOpen.Should().BeFalse();
        s_windows.Where(name => Window(_hud, name).IsOpen).Should().BeEmpty();
    }

    [Fact]
    public void CloseButtonAndContains_SettingsAndInventory_OnlyTheInventoryHasAWindowCloseButton()
    {
        foreach (string name in new[] { Settings, nameof(PlayerWindow) })
        {
            using HudOverlayRenderer hud = Renderer();
            Open(hud, name);
            bool anyClose = false;
            bool anyInside = false;
            foreach (Vector2 point in Grid())
            {
                anyClose |= hud.Input.TryHitTestModalCloseButton(point, Width, Height);
                anyInside |= hud.Input.IsPointInActiveModal(point, Width, Height);
            }

            anyClose.Should().Be(name != Settings, $"the inventory has the shared frame's close button, settings pages close through their own ({name})");
            anyInside.Should().BeTrue($"{name} covers part of the screen");
        }
    }

    [Fact]
    public void Open_AnotherWindow_PutsAwayWhatTheReplacedOneHeld()
    {
        Open(_hud, nameof(FurnaceWindow));
        _hud.FurnaceWindow.DragSlot = 4;

        Open(_hud, nameof(ForgeWindow));

        _hud.FurnaceWindow.DragSlot.Should().Be(-1);
    }

    [Fact]
    public void OpenOrToggle_Open_ClosesSettingsAndTheWindowUnderIt()
    {
        Open(_hud, nameof(FurnaceWindow));
        _hud.FurnaceWindow.DragSlot = 4;
        Open(_hud, Settings);

        _hud.PlayerWindow.OpenOrToggle(_world, PlayerModalTab.Crafting).Should().BeTrue();

        s_windows.Where(name => Window(_hud, name).IsOpen).Should().Equal(nameof(PlayerWindow));
        _hud.FurnaceWindow.DragSlot.Should().Be(-1);
    }

    [Fact]
    public void OpenOrToggle_ToggleOff_LeavesSettingsAboveOpen()
    {
        _ = _hud.PlayerWindow.OpenOrToggle(_world, PlayerModalTab.Inventory);
        Open(_hud, Settings);

        _hud.PlayerWindow.OpenOrToggle(_world, PlayerModalTab.Inventory).Should().BeTrue();

        this.Windows.Current.Should().BeSameAs(_hud.SettingsWindow);
        _hud.PlayerWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void OpenSettings_ClosesTheRest()
    {
        Open(_hud, nameof(ForgeWindow));

        _hud.OpenSettings();

        s_windows.Where(name => Window(_hud, name).IsOpen).Should().Equal(Settings);
    }

    [Fact]
    public void Displayed_AfterClose_ShowsTheLastViewWhileTheWindowFadesOut()
    {
        FurnaceView furnace = Furnace();
        _hud.FurnaceWindow.Show(furnace);
        this.Windows.Step(1f);

        _hud.FurnaceWindow.Show(null);
        this.Windows.Step(0.01f);

        this.Windows.HasOpen.Should().BeFalse();
        this.Windows.Displayed.Should().BeSameAs(_hud.FurnaceWindow);
        _hud.FurnaceWindow.Content.Should().BeNull();
        _hud.FurnaceWindow.Displayed.Should().BeSameAs(furnace);

        this.Windows.Step(10f);
        _hud.FurnaceWindow.Displayed.Should().BeNull("the snapshot is only drawn while the close animation plays");
    }

    [Fact]
    public void Close_TheWindowUnderSettings_LeavesSettingsOpen()
    {
        Open(_hud, nameof(TradeWindow));
        Open(_hud, Settings);

        _hud.TradeWindow.Show(null);

        this.Windows.Current.Should().BeSameAs(_hud.SettingsWindow);
        this.Windows.Close(_hud.SettingsWindow);
        this.Windows.HasOpen.Should().BeFalse();
    }

    private static bool IsRefused(string first, string second) => first == nameof(PlayerTradeWindow) && s_serverViews.Contains(second);

    private static string Winner(string first, string second) => first == Settings || IsRefused(first, second) ? first : second;

    // The world map reads the terrain under it when it is given a click.
    private static IWorldSession Session()
    {
        IWorldSession session = QuietWorld.For<IWorldSession>();
        session.ChunkWorld.Returns(new ChunkWorld2D(new ProceduralWorldGenerator(9001UL), 32));
        return session;
    }

    private static HudWindowInput Press() => new(new Vector2(1f, 1f), Width, Height, LeftPressed: true);

    private void Escape()
    {
        InventoryInputController inventory = new(_session);
        GameplayHotkeyRouter router = new(_session, _hud, _hud.State, inventory, static () => { });
        DesktopInputFrame frame = default(DesktopInputFrame) with { EscapePressed = true };
        router.RouteEscape(in frame);
    }

    private static HudOverlayRenderer Renderer() =>
        new(Substitute.For<IGraphicsDevice>(), string.Empty, Substitute.For<IVectorArtLibrary>(), new HudUiState());

    private static HudWindow Window(HudOverlayRenderer hud, string name) =>
        hud.State.Windows.All.Single(window => window.GetType().Name == name);

    // A window that mirrors the server is opened by what it shows.
    private static void Open(HudOverlayRenderer hud, string name)
    {
        switch (name)
        {
            case nameof(TradeWindow):
                hud.TradeWindow.Show(new TraderView(1UL, TraderKind.None, 0L, DateTimeOffset.UnixEpoch, [], [], [], [], [], [], CanRepair: false));
                break;
            case nameof(RepairWindow):
                hud.RepairWindow.State.Begin(RepairVenue.Blacksmith);
                hud.State.Windows.Open(hud.RepairWindow);
                break;
            case nameof(FurnaceWindow):
                hud.FurnaceWindow.Show(Furnace());
                break;
            case nameof(ChestWindow):
                hud.ChestWindow.Show(new ChestView(0, 0, 27, new ItemSlot[27]));
                break;
            case nameof(GuildVaultWindow):
                hud.GuildVaultWindow.Show(new GuildVaultContents(1, 18, 0L, 0L, 10_000L, 5, new ItemSlot[54], []));
                break;
            case nameof(MailWindow):
                hud.MailWindow.Show(new MailContents(0, 0, [], 20L, 30L, 2, 100_000_000L));
                break;
            case nameof(AuctionWindow):
                hud.AuctionWindow.Show(new AuctionContents(new AuctionTerms(2, 5, 1L, 1L, 100_000_000L, 10), 0, 0, [], [], []));
                break;
            case nameof(PlayerTradeWindow):
                hud.PlayerTradeWindow.Show(new PlayerTradeView(1u, PlayerTradePhase.Open, 2UL, "Partner", 0u, DateTimeOffset.UnixEpoch, false, false, false, false, 0L, 0L, [], []));
                break;
            default:
                hud.State.Windows.Open(Window(hud, name));
                break;
        }
    }

    private static FurnaceView Furnace() => new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0f, 0f, false, DateTimeOffset.UnixEpoch);

    private static IEnumerable<Vector2> Grid()
    {
        for (float y = 4f; y < Height; y += 12f)
        {
            for (float x = 4f; x < Width; x += 12f)
            {
                yield return new Vector2(x, y);
            }
        }
    }

    private sealed class ProbeWindow : HudWindow
    {
        public int Clicks { get; private set; }

        public int Wheels { get; private set; }

        internal override void Render(in HudWindowFrame frame)
        {
        }

        internal override bool HandlePointer(IWorldSession session, in HudWindowInput input)
        {
            this.Clicks++;
            return true;
        }

        internal override bool HandleWheel(IWorldSession session, in HudWindowInput input, int notches)
        {
            this.Wheels++;
            return true;
        }
    }
}
