// Copyright (c) 2026 PPN Systems. All rights reserved.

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
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Characterization of which open modal wins when several are open at once (written against the separate Show* flags
/// before they became one modal set): the drawn kind, the close-button hit-test and the contains-point hit-test each
/// keep their own priority order, and the open/close methods keep closing exactly what they closed.
/// </summary>
public sealed class HudModalPriorityTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    // Priority orders as the dispatch had them, highest first.
    private static readonly HudModalKind[] s_drawOrder =
        [HudModalKind.Settings, HudModalKind.Player, HudModalKind.SkillMaster, HudModalKind.LuckyWheel, HudModalKind.Tower, HudModalKind.Festival, HudModalKind.Quests, HudModalKind.Rift, HudModalKind.Waystones, HudModalKind.Trade, HudModalKind.Repair, HudModalKind.Furnace, HudModalKind.Chest, HudModalKind.GuildVault, HudModalKind.Auction, HudModalKind.Mail, HudModalKind.PlayerTrade, HudModalKind.Forge, HudModalKind.Social, HudModalKind.BountyBoard, HudModalKind.Codex, HudModalKind.Pets, HudModalKind.WorldMap];

    private static readonly HudModalKind[] s_closeOrder =
        [HudModalKind.Forge, HudModalKind.SkillMaster, HudModalKind.LuckyWheel, HudModalKind.Tower, HudModalKind.Festival, HudModalKind.Quests, HudModalKind.Rift, HudModalKind.Waystones, HudModalKind.Trade, HudModalKind.Repair, HudModalKind.Furnace, HudModalKind.Chest, HudModalKind.GuildVault, HudModalKind.Auction, HudModalKind.Mail, HudModalKind.BountyBoard, HudModalKind.Codex, HudModalKind.Pets, HudModalKind.PlayerTrade, HudModalKind.Social, HudModalKind.WorldMap, HudModalKind.Player];

    private static readonly HudModalKind[] s_containsOrder =
        [HudModalKind.WorldMap, HudModalKind.Settings, HudModalKind.Player, HudModalKind.SkillMaster, HudModalKind.LuckyWheel, HudModalKind.Tower, HudModalKind.Festival, HudModalKind.Quests, HudModalKind.Rift, HudModalKind.Waystones, HudModalKind.Forge, HudModalKind.Trade, HudModalKind.Repair, HudModalKind.Furnace, HudModalKind.Chest, HudModalKind.GuildVault, HudModalKind.Auction, HudModalKind.Mail, HudModalKind.BountyBoard, HudModalKind.Codex, HudModalKind.Pets, HudModalKind.PlayerTrade, HudModalKind.Social];

    private static readonly HudModalKind[] s_clickOrder =
        [HudModalKind.SkillMaster, HudModalKind.LuckyWheel, HudModalKind.Rift, HudModalKind.Waystones, HudModalKind.Tower, HudModalKind.Pets, HudModalKind.Quests, HudModalKind.Festival, HudModalKind.Codex];

    private readonly HudUiState _state = new();
    private readonly HudOverlayRenderer _hud;
    private readonly IWorldReadModel _world = QuietWorld.For<IWorldReadModel>();

    public HudModalPriorityTests() =>
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state);

    public void Dispose() => _hud.Dispose();

    public static TheoryData<HudModalKind> Kinds() => [.. s_drawOrder];

    public static TheoryData<HudModalKind, HudModalKind> Pairs()
    {
        TheoryData<HudModalKind, HudModalKind> pairs = new();
        foreach (HudModalKind a in s_drawOrder)
        {
            foreach (HudModalKind b in s_drawOrder)
            {
                if (a < b)
                {
                    pairs.Add(a, b);
                }
            }
        }

        return pairs;
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Open_SingleKind_IsTheCurrentKindAndCountsAsActive(HudModalKind kind)
    {
        Open(_state, kind);

        _state.HasActiveModal.Should().BeTrue();
        _state.CurrentModalKind.Should().Be(kind);
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void CurrentModalKind_TwoOpen_FollowsTheDrawOrder(HudModalKind a, HudModalKind b)
    {
        Open(_state, a);
        Open(_state, b);

        _state.CurrentModalKind.Should().Be(Winner(s_drawOrder, a, b));
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void TryHitTestModalCloseButton_TwoOpen_AnswersLikeTheCloseOrderWinnerAlone(HudModalKind a, HudModalKind b)
    {
        Open(_state, a);
        Open(_state, b);
        HudModalKind winner = Winner(s_closeOrder, a, b);

        using HudOverlayRenderer alone = new(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), Single(winner));
        foreach (Vector2 point in Grid())
        {
            _hud.Input.TryHitTestModalCloseButton(point, Width, Height).Should().Be(
                alone.Input.TryHitTestModalCloseButton(point, Width, Height),
                $"{a}+{b} at {point}: the close button belongs to {winner}");
        }
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void IsPointInActiveModal_TwoOpen_AnswersLikeTheContainsOrderWinnerAlone(HudModalKind a, HudModalKind b)
    {
        Open(_state, a);
        Open(_state, b);
        HudModalKind winner = Winner(s_containsOrder, a, b);

        using HudOverlayRenderer alone = new(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), Single(winner));
        foreach (Vector2 point in Grid())
        {
            _hud.Input.IsPointInActiveModal(point, Width, Height).Should().Be(
                alone.Input.IsPointInActiveModal(point, Width, Height),
                $"{a}+{b} at {point}: the window under the cursor is {winner}");
        }
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void Drawn_TwoOpen_FollowsTheDrawOrder(HudModalKind a, HudModalKind b)
    {
        Open(_state, a);
        Open(_state, b);

        _state.StepModalTransition(0.01f);

        _state.DisplayedModalKind.Should().Be(Winner(s_drawOrder, a, b), "the same window is drawn and takes the wheel");
    }

    // A pointer-only window that closes on a click beside it shows which one had the click.
    [Theory]
    [MemberData(nameof(Pairs))]
    public void RouteWindowClick_TwoOpen_GoesToTheClickOrderWinner(HudModalKind a, HudModalKind b)
    {
        Open(_state, a);
        Open(_state, b);
        bool pointerOnly = s_clickOrder.Contains(a) || s_clickOrder.Contains(b);
        HudModalKind winner = pointerOnly ? Winner(s_clickOrder, a, b) : HudModalKind.None;

        bool taken = _hud.Input.RouteWindowClick(
            _world, Substitute.For<IGameplayController>(), Substitute.For<ITraderSession>(), Substitute.For<ISocialSession>(),
            new Vector2(1f, 1f), leftClickPressed: true, Width, Height);

        taken.Should().Be(pointerOnly);
        foreach (HudModalKind kind in new[] { a, b })
        {
            if (kind != winner)
            {
                _state.IsOpen(kind).Should().BeTrue($"{a}+{b}: only {winner} had the click");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void CloseAllModals_TwoOpen_EscapeClosesBoth(HudModalKind a, HudModalKind b)
    {
        Open(_state, a);
        Open(_state, b);

        _state.CloseAllModals();

        _state.HasActiveModal.Should().BeFalse();
    }

    [Fact]
    public void CloseButtonAndContains_SettingsAndInventory_OnlyTheInventoryHasAWindowCloseButton()
    {
        foreach (HudModalKind kind in new[] { HudModalKind.Settings, HudModalKind.Player })
        {
            HudUiState state = Single(kind);
            using HudOverlayRenderer hud = new(Substitute.For<IGraphicsDevice>(), string.Empty,
                Substitute.For<IVectorArtLibrary>(), state);
            bool anyClose = false;
            bool anyInside = false;
            foreach (Vector2 point in Grid())
            {
                anyClose |= hud.Input.TryHitTestModalCloseButton(point, Width, Height);
                anyInside |= hud.Input.IsPointInActiveModal(point, Width, Height);
            }

            anyClose.Should().Be(kind == HudModalKind.Player, $"the inventory has the shared frame's close button, settings pages close through their own ({kind})");
            anyInside.Should().BeTrue($"{kind} covers part of the screen");
        }
    }

    [Fact]
    public void OpenOrTogglePlayerTab_Open_ClosesEveryOtherKindIncludingFurnaceAndPlayerTrade()
    {
        foreach (HudModalKind kind in s_drawOrder)
        {
            Open(_state, kind);
        }

        _state.FurnaceDragSlot = 4;
        _state.OpenOrTogglePlayerTab(_world, PlayerModalTab.Crafting).Should().BeTrue();

        _state.CurrentModalKind.Should().Be(HudModalKind.Player);
        _state.ShowForgeModal.Should().BeFalse();
        _state.ShowSettingsModal.Should().BeFalse();
        _state.ShowWorldMapModal.Should().BeFalse();
        _state.Trader.Should().BeNull();
        _state.Furnace.Should().BeNull();
        _state.PlayerTrade.Should().BeNull();
        _state.Repair.IsOpen.Should().BeFalse();
        _state.FurnaceDragSlot.Should().Be(-1);
    }

    [Fact]
    public void OpenOrTogglePlayerTab_ToggleOff_ClosesOnlyThePlayerWindowAndTrader()
    {
        _ = _state.OpenOrTogglePlayerTab(_world, PlayerModalTab.Inventory);
        Open(_state, HudModalKind.Trade);
        Open(_state, HudModalKind.Furnace);
        Open(_state, HudModalKind.PlayerTrade);
        Open(_state, HudModalKind.Forge);

        _state.OpenOrTogglePlayerTab(_world, PlayerModalTab.Inventory).Should().BeTrue();

        _state.ShowPlayerModal.Should().BeFalse();
        _state.Trader.Should().BeNull();
        _state.Furnace.Should().NotBeNull("the toggle-off path never closed the furnace");
        _state.PlayerTrade.Should().NotBeNull("the toggle-off path never closed the player trade");
        _state.ShowForgeModal.Should().BeTrue("the toggle-off path never closed the forge");
        _state.CurrentModalKind.Should().Be(HudModalKind.Furnace);
    }

    [Fact]
    public void CloseAllModals_EveryKindOpen_LeavesNoneOpen()
    {
        // Every value of the enum, so a kind added later must be opened by Open (it throws otherwise) and closed here.
        HudModalKind[] kinds = [.. Enum.GetValues<HudModalKind>().Where(k => k != HudModalKind.None)];
        foreach (HudModalKind kind in kinds)
        {
            Open(_state, kind);
            _state.IsOpen(kind).Should().BeTrue($"{kind} was just opened");
        }

        _state.FurnaceDragSlot = 4;
        _state.CloseAllModals();

        kinds.Where(_state.IsOpen).Should().BeEmpty();
        _state.HasActiveModal.Should().BeFalse();
        _state.FurnaceDragSlot.Should().Be(-1);
    }

    [Fact]
    public void CloseAllModals_KeepSettings_LeavesSettingsOpen()
    {
        Open(_state, HudModalKind.Settings);
        Open(_state, HudModalKind.Forge);

        _state.CloseAllModals(keepSettings: true);

        _state.CurrentModalKind.Should().Be(HudModalKind.Settings);
        _state.ShowForgeModal.Should().BeFalse();
    }

    [Fact]
    public void OpenSettings_ClosesTheRest()
    {
        Open(_state, HudModalKind.Forge);
        Open(_state, HudModalKind.PlayerTrade);
        Open(_state, HudModalKind.Furnace);

        _state.OpenSettings();

        _state.ShowSettingsModal.Should().BeTrue();
        _state.ShowForgeModal.Should().BeFalse();
        _state.PlayerTrade.Should().BeNull();
        _state.Furnace.Should().BeNull();
    }

    [Fact]
    public void DisplayedViews_AfterClose_ShowTheLastOpenViewWhileTheWindowFadesOut()
    {
        FurnaceView furnace = Furnace();
        _state.Furnace = furnace;
        _state.StepModalTransition(1f);

        _state.Furnace = null;
        _state.StepModalTransition(0.01f);

        _state.HasActiveModal.Should().BeFalse();
        _state.DisplayedModalKind.Should().Be(HudModalKind.Furnace);
        _state.DisplayedFurnace.Should().BeSameAs(furnace);

        _state.StepModalTransition(10f);
        _state.DisplayedFurnace.Should().BeNull("the snapshot is only drawn while the close animation plays");
    }

    [Fact]
    public void Setters_ClearingOneKind_LeaveTheOthersOpen()
    {
        Open(_state, HudModalKind.Trade);
        Open(_state, HudModalKind.WorldMap);

        _state.Trader = null;

        _state.CurrentModalKind.Should().Be(HudModalKind.WorldMap);
        _state.ShowWorldMapModal = false;
        _state.HasActiveModal.Should().BeFalse();
        _state.CurrentModalKind.Should().Be(HudModalKind.None);
    }

    private static HudModalKind Winner(HudModalKind[] order, HudModalKind a, HudModalKind b)
    {
        int ia = Array.IndexOf(order, a);
        int ib = Array.IndexOf(order, b);
        return ia < 0 ? b : ib < 0 ? a : ia < ib ? a : b;
    }

    private static HudUiState Single(HudModalKind kind)
    {
        HudUiState state = new();
        Open(state, kind);
        return state;
    }

    private static void Open(HudUiState state, HudModalKind kind)
    {
        switch (kind)
        {
            case HudModalKind.Settings:
                state.ShowSettingsModal = true;
                break;
            case HudModalKind.Player:
                state.ShowPlayerModal = true;
                break;
            case HudModalKind.Quests:
                state.ShowQuestModal = true;
                break;
            case HudModalKind.Tower:
                state.ShowTowerModal = true;
                break;
            case HudModalKind.Rift:
                state.ShowRiftModal = true;
                break;
            case HudModalKind.Waystones:
                state.ShowWaystoneModal = true;
                break;
            case HudModalKind.Trade:
                state.Trader = new TraderView(1UL, TraderKind.None, 0L, DateTimeOffset.UnixEpoch, [], [], [], [], [], [], CanRepair: false);
                break;
            case HudModalKind.Repair:
                state.Repair.Open(RepairVenue.Blacksmith);
                break;
            case HudModalKind.Furnace:
                state.Furnace = Furnace();
                break;
            case HudModalKind.Chest:
                state.Chest = new ChestView(0, 0, 27, new ItemSlot[27]);
                break;
            case HudModalKind.GuildVault:
                state.GuildVault = new GuildVaultContents(1, 18, 0L, 0L, 10_000L, 5, new ItemSlot[54], []);
                break;
            case HudModalKind.Mail:
                state.Mail = new MailContents(0, 0, [], 20L, 30L, 2, 100_000_000L);
                break;
            case HudModalKind.Festival:
                state.ShowFestivalModal = true;
                break;
            case HudModalKind.Auction:
                state.Auction = new AuctionContents(new AuctionTerms(2, 5, 1L, 1L, 100_000_000L, 10), 0, 0, [], [], []);
                break;
            case HudModalKind.PlayerTrade:
                state.PlayerTrade = new PlayerTradeView(1u, PlayerTradePhase.Open, 2UL, "Partner", 0u, DateTimeOffset.UnixEpoch, false, false, false, false, 0L, 0L, [], []);
                break;
            case HudModalKind.Forge:
                state.ShowForgeModal = true;
                break;
            case HudModalKind.Social:
                state.ShowSocialModal = true;
                break;
            case HudModalKind.BountyBoard:
                state.ShowBountyBoardModal = true;
                break;
            case HudModalKind.SkillMaster:
                state.ShowSkillMasterModal = true;
                break;
            case HudModalKind.LuckyWheel:
                state.ShowLuckyWheelModal = true;
                break;
            case HudModalKind.Codex:
                state.ShowCodexModal = true;
                break;
            case HudModalKind.Pets:
                state.ShowPetModal = true;
                break;
            case HudModalKind.WorldMap:
                state.ShowWorldMapModal = true;
                break;
            case HudModalKind.None:
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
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
}
