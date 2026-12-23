// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Gameplay.Repair;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Holds every <see cref="HudModalKind"/> to the keyboard contract of <c>docs/art/hud-ui.md</c>: a new window without a row
/// in <see cref="s_windowKeys"/>, an Escape path or a focusable control fails here.
/// </summary>
public sealed class WindowKeyboardContractTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    // The key that toggles each window; a default frame for windows an NPC, a tile or a player opens.
    private static readonly Dictionary<HudModalKind, string?> s_windowKeys = new()
    {
        [HudModalKind.Settings] = null,
        [HudModalKind.Player] = "inventory",
        [HudModalKind.Trade] = null,
        [HudModalKind.Repair] = "repair",
        [HudModalKind.Forge] = "forge",
        [HudModalKind.WorldMap] = "map",
        [HudModalKind.Furnace] = null,
        [HudModalKind.Chest] = null,
        [HudModalKind.BountyBoard] = null,
        [HudModalKind.Codex] = "codex",
        [HudModalKind.SkillMaster] = null,
        [HudModalKind.LuckyWheel] = null,
        [HudModalKind.PlayerTrade] = null,
        [HudModalKind.Social] = "social",
        [HudModalKind.GuildVault] = null,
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
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), Substitute.For<IVectorArtLibrary>(), _state, uiSettings: new UiSettings());
        InventoryInputController inventory = new(_fake);
        RepairInteraction repair = new(_fake, _state, new DesktopOptions(), _uiScale);
        _router = new GameplayHotkeyRouter(_fake, _hud, _state, inventory, repair, () =>
        {
            bool open = !_state.ShowForgeModal;
            _state.CloseAllModals();
            _state.ShowForgeModal = open;
        });
    }

    public static TheoryData<HudModalKind> Windows()
    {
        TheoryData<HudModalKind> data = new();
        foreach (HudModalKind kind in Enum.GetValues<HudModalKind>().Where(k => k != HudModalKind.None))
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
        s_windowKeys.Keys.Should().BeEquivalentTo(Enum.GetValues<HudModalKind>().Where(k => k != HudModalKind.None));

    [Theory]
    [MemberData(nameof(Windows))]
    public void Escape_ClosesTheWindow(HudModalKind kind)
    {
        this.Open(kind);

        _router.RouteEscape(default(DesktopInputFrame) with { EscapePressed = true });

        _state.HasActiveModal.Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void OwnKey_TogglesTheWindow(HudModalKind kind)
    {
        if (s_windowKeys[kind] is not { } key)
        {
            return;
        }

        _router.RouteToggles(Key(key));
        _state.IsOpen(kind).Should().BeTrue();

        _router.RouteToggles(Key(key));
        _state.HasActiveModal.Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void AnotherWindowsKey_SwitchesToThatWindow(HudModalKind kind)
    {
        foreach ((HudModalKind other, string? key) in s_windowKeys)
        {
            if (other == kind || key is null)
            {
                continue;
            }

            this.Open(kind);

            _router.RouteToggles(Key(key));

            _state.IsOpen(other).Should().BeTrue($"the {key} key is pressed over {kind}");
            _state.IsOpen(kind).Should().BeFalse($"the {key} key switches away from {kind}");
            _state.CloseAllModals();
        }
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void Tab_FocusesAControlAndEnterClicksIt(HudModalKind kind)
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
        this.Open(HudModalKind.Settings);
        Vector2 first = this.Focus(backwards: false);
        Vector2 second = this.Focus(backwards: false);

        second.Should().NotBe(first);
        this.Focus(backwards: true).Should().Be(first);
    }

    [Fact]
    public void Enter_WithoutFocus_PressesNothing()
    {
        this.Open(HudModalKind.Trade);

        this.Apply(default(DesktopInputFrame) with { ConfirmPressed = true }).LeftClickPressed.Should().BeFalse();
    }

    [Fact]
    public void TextField_KeepsTabAndEnter()
    {
        this.Open(HudModalKind.Social);
        _state.Chat.BeginTyping();

        DesktopInputFrame frame = this.Apply(default(DesktopInputFrame) with { ChatTabPressed = true, ConfirmPressed = true });

        frame.ChatTabPressed.Should().BeTrue();
        frame.ConfirmPressed.Should().BeTrue();
        frame.LeftClickPressed.Should().BeFalse();
    }

    [Theory]
    [InlineData(SocialConfirmKind.RemoveFriend, false)]
    [InlineData(SocialConfirmKind.DisbandGuild, false)]
    [InlineData(SocialConfirmKind.TransferLeader, true)]
    public void SocialDialog_EnterConfirmsOnlyWhatDestroysNothing(SocialConfirmKind kind, bool confirms)
    {
        this.Open(HudModalKind.Social);
        _state.Social.OpenConfirm(kind, "Friend");

        _ = _hud.Input.HandleSocialEnter(_fake.Inner.Social, localBalance: 0L);

        _state.Social.HasConfirmDialog.Should().Be(!confirms);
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

    private void Open(HudModalKind kind)
    {
        _state.CloseAllModals();
        switch (kind)
        {
            case HudModalKind.Settings:
                _hud.OpenSettings(SettingsPage.Menu);
                break;
            case HudModalKind.Player:
                _state.ActivePlayerTab = PlayerModalTab.Inventory;
                _state.ShowPlayerModal = true;
                break;
            case HudModalKind.Trade:
                _state.Trader = new TraderView(1UL, TraderKind.None, 0L, DateTimeOffset.UnixEpoch, [], [], [], [], [], [], CanRepair: false);
                break;
            case HudModalKind.Repair:
                _state.Repair.Open(RepairVenue.Station);
                break;
            case HudModalKind.Forge:
                _state.ShowForgeModal = true;
                break;
            case HudModalKind.WorldMap:
                _state.ShowWorldMapModal = true;
                break;
            case HudModalKind.Furnace:
                _state.Furnace = new FurnaceView(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0f, 0f, false, DateTimeOffset.UnixEpoch);
                break;
            case HudModalKind.Chest:
                _state.Chest = new ChestView(0, 0, 27, new ItemSlot[27]);
                break;
            case HudModalKind.BountyBoard:
                _state.ShowBountyBoardModal = true;
                break;
            case HudModalKind.Codex:
                _state.ShowCodexModal = true;
                break;
            case HudModalKind.SkillMaster:
                _state.ShowSkillMasterModal = true;
                break;
            case HudModalKind.LuckyWheel:
                _state.ShowLuckyWheelModal = true;
                break;
            case HudModalKind.GuildVault:
                _state.GuildVault = new GuildVaultContents(1, 54, 0L, 0L, 100L, 1, new ItemSlot[54], []);
                break;
            case HudModalKind.PlayerTrade:
                _state.PlayerTrade = new PlayerTradeView(1u, PlayerTradePhase.Open, 2UL, "Partner", 0u, DateTimeOffset.UnixEpoch, false, false, false, false, 0L, 0L, [], []);
                break;
            case HudModalKind.Social:
                _state.ShowSocialModal = true;
                break;
            case HudModalKind.None:
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "add the new window here");
        }

        _state.IsOpen(kind).Should().BeTrue();
    }
}
