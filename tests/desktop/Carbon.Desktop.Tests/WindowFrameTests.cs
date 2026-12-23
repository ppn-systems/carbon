// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Trade;
using Carbon.Desktop.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Tests;

/// <summary>The shared window frame, button states and close buttons of in-world windows (docs/art/hud-ui.md).</summary>
public sealed class WindowFrameTests : IAsyncDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private static readonly RectangleF s_button = new(10f, 10f, 100f, 30f);
    private static readonly Vector2 s_inside = new(20f, 20f);

    private readonly HudUiState _state = new();
    private readonly HudOverlayRenderer _hud;

    public WindowFrameTests() =>
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), Substitute.For<IVectorArtLibrary>(), _state, uiSettings: new UiSettings());

    private readonly RecordingWorldSession _session = new();

    public ValueTask DisposeAsync()
    {
        _hud.Dispose();
        return _session.DisposeAsync();
    }

    [Fact]
    public void Resolve_FollowsCursorButtonAndAvailability()
    {
        UiButton.Resolve(in s_button, null, pointerDown: true).Should().Be(UiButtonState.Normal);
        UiButton.Resolve(in s_button, new Vector2(500f, 500f), pointerDown: true).Should().Be(UiButtonState.Normal);
        UiButton.Resolve(in s_button, s_inside, pointerDown: false).Should().Be(UiButtonState.Hover);
        UiButton.Resolve(in s_button, s_inside, pointerDown: true).Should().Be(UiButtonState.Pressed);
        UiButton.Resolve(in s_button, s_inside, pointerDown: true, enabled: false).Should().Be(UiButtonState.Disabled);
    }

    [Fact]
    public void Fill_TellsStatesAndKindsApart_AndDisabledLooksTheSameForEveryKind()
    {
        foreach (UiButtonKind kind in Enum.GetValues<UiButtonKind>())
        {
            ColorRgba[] fills = Array.ConvertAll(Enum.GetValues<UiButtonState>(), s => UiButton.Fill(kind, s));
            fills.Should().OnlyHaveUniqueItems();
            UiButton.Fill(kind, UiButtonState.Disabled).Should().Be(UiPalette.ButtonDisabledFill);
        }

        UiButton.Fill(UiButtonKind.Danger, UiButtonState.Normal).Should().NotBe(UiButton.Fill(UiButtonKind.Primary, UiButtonState.Normal));
    }

    [Fact]
    public void ConfirmDialogs_DrawDestructiveActionsAsDanger()
    {
        InventoryConfirmDialog.ConfirmKind(InventoryDialogKind.ConfirmDrop).Should().Be(UiButtonKind.Danger);
        InventoryConfirmDialog.ConfirmKind(InventoryDialogKind.Split).Should().Be(UiButtonKind.Primary);
        SocialConfirmDialog.ConfirmKind(SocialConfirmKind.RemoveFriend).Should().Be(UiButtonKind.Danger);
        SocialConfirmDialog.ConfirmKind(SocialConfirmKind.TransferLeader).Should().Be(UiButtonKind.Primary);
    }

    [Theory]
    [InlineData(true, 101, UiButtonState.Disabled)]
    [InlineData(true, 100, UiButtonState.Normal)]
    [InlineData(false, 101, UiButtonState.Normal)]
    public void TradeCommitButton_BuyOverTheBalance_IsDisabled(bool isBuy, long total, UiButtonState expected) =>
        TradeModalWidget.CommitState(in s_button, lines: 1, isPending: false, isBuy, total, balance: 100, mouse: null, pointerDown: false)
            .Should().Be(expected);

    [Fact]
    public void TradeCloseButton_IsHitWhereItIsDrawn()
    {
        (float ox, float oy) = TradeModalLayout.Origin(Width, Height);
        RectangleF drawn = UiWindowFrame.CloseRect(new RectangleF(ox, oy, TradeModalLayout.PanelW, TradeModalLayout.PanelH));

        TradeModalWidget.TryHitTestCloseButton(Center(drawn), Width, Height).Should().BeTrue();
        TradeModalWidget.TryHitTestCloseButton(Center(drawn) - new Vector2(drawn.Width, 0f), Width, Height).Should().BeFalse();
    }

    [Fact]
    public void InventoryCloseButton_Click_ClosesTheWindow()
    {
        InventoryInputController controller = new(_session);
        controller.AttachHud(_hud);
        Vector2 close = this.OpenInventoryAndGetCloseCenter();

        _hud.Input.TryHitTestModalCloseButton(close, Width, Height).Should().BeTrue();
        DesktopInputFrame click = default(DesktopInputFrame) with { LeftClickPressed = true, LeftMouseDown = true, MouseScreenPosition = close };
        controller.HandleTabInput(in click, Width, Height);

        _state.ShowPlayerModal.Should().BeFalse();
    }

    [Fact]
    public void InventoryCloseButton_WhileCarryingAnItem_IsInsideTheWindowSoNothingIsDropped()
    {
        Vector2 close = this.OpenInventoryAndGetCloseCenter();
        _state.CarriedInventorySlot = PlayerInventoryLayout.BackpackStart;

        ((IInventoryInputHud)_hud).IsPointInActiveModal(close, Width, Height).Should().BeTrue();
    }

    private Vector2 OpenInventoryAndGetCloseCenter()
    {
        _state.ShowPlayerModal = true;
        _state.ActivePlayerTab = PlayerModalTab.Inventory;
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(Width, Height);
        return Center(UiWindowFrame.CloseRect(new RectangleF(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH), layout.Scale));
    }

    private static Vector2 Center(RectangleF r) => new(r.X + (r.Width * 0.5f), r.Y + (r.Height * 0.5f));

}
