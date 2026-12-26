// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Effects.Forge;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Hud;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Desktop.Hud.Repair;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Windows;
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
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state);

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
        InventoryQuestion.ConfirmKind(InventoryDialogKind.ConfirmDrop).Should().Be(UiButtonKind.Danger);
        InventoryQuestion.ConfirmKind(InventoryDialogKind.Split).Should().Be(UiButtonKind.Primary);
        SocialConfirm.ConfirmKind(SocialConfirmKind.RemoveFriend).Should().Be(UiButtonKind.Danger);
        SocialConfirm.ConfirmKind(SocialConfirmKind.TransferLeader).Should().Be(UiButtonKind.Primary);
    }

    [Theory]
    [InlineData(true, 101, false)]
    [InlineData(true, 100, true)]
    [InlineData(false, 101, true)]
    public void TradeCommit_BuyOverTheBalance_IsOff(bool isBuy, long total, bool expected) =>
        TradeWindowRules.CanCommit(lines: 1, isPending: false, isBuy, total, balance: 100).Should().Be(expected);

    [Fact]
    public void TradeCloseButton_IsHitWhereItIsDrawn()
    {
        RectangleF drawn = UiWindowFrame.CloseRect(TradeModalLayout.For(Width, Height, 0, 0).Window);

        TradeModalWidget.TryHitTestCloseButton(Center(drawn), Width, Height).Should().BeTrue();
        TradeModalWidget.TryHitTestCloseButton(Center(drawn) - new Vector2(drawn.Width, 0f), Width, Height).Should().BeFalse();
    }

    [Fact]
    public void InventoryCloseButton_Click_ClosesTheWindow()
    {
        InventoryInputController controller = new(_session);
        controller.AttachHud(_hud.InventoryInput);
        Vector2 close = this.OpenInventoryAndGetCloseCenter();

        _hud.Input.TryHitTestModalCloseButton(close, Width, Height).Should().BeTrue();
        DesktopInputFrame click = default(DesktopInputFrame) with { LeftClickPressed = true, LeftMouseDown = true, MouseScreenPosition = close };
        controller.HandleTabInput(in click, Width, Height);

        _hud.PlayerWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void InventoryCloseButton_WhileCarryingAnItem_IsInsideTheWindowSoNothingIsDropped()
    {
        Vector2 close = this.OpenInventoryAndGetCloseCenter();
        _hud.InventoryTab.CarriedSlot = PlayerInventoryLayout.BackpackStart;

        _hud.InventoryInput.IsPointInActiveModal(close, Width, Height).Should().BeTrue();
    }

    private Vector2 OpenInventoryAndGetCloseCenter()
    {
        _hud.State.Windows.Open(_hud.PlayerWindow);
        _hud.PlayerWindow.ActiveTab = PlayerModalTab.Inventory;
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(Width, Height);
        return Center(UiWindowFrame.CloseRect(new RectangleF(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH), layout.Scale));
    }

    private static Vector2 Center(RectangleF r) => new(r.X + (r.Width * 0.5f), r.Y + (r.Height * 0.5f));

    [Theory]
    [InlineData("crafting")]
    [InlineData("forge")]
    [InlineData("repair")]
    public async Task MakingWindow_DrawsItsCloseCrossWhereItIsHit(string window)
    {
        SyncedItemCatalog items = new();
        items.Apply(CraftingExplainTests.Catalog("items", "recipes", "enhancement", "repair", "crafting_fees")).Should().BeTrue();
        SubstituteWorldSession world = new();
        await using ConfiguredAsyncDisposable scope = world.ConfigureAwait(true);
        world.Inner.Items.Returns(items);
        using HeadlessGeometry geometry = new();
        RectangleF close = DrawMakingWindow(window, geometry.Batch, world);
        uint ink = GeometryCapture.Packed(UiPalette.TextPrimary);

        bool drawn = false;
        foreach (VertexColor vertex in geometry.Vertices)
        {
            drawn |= vertex.Color == ink && close.Contains(vertex.Position);
        }

        drawn.Should().BeTrue("the {0} window draws the frame's cross itself", window);
    }

    private static RectangleF DrawMakingWindow(string window, GeometryBatch batch, SubstituteWorldSession world)
    {
        switch (window)
        {
            case "crafting":
                new CraftingModalWidget().DrawGeometry(batch, world, null, Width, Height);
                PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(Width, Height);
                return UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout));
            case "forge":
                new ForgeAnvilModalWidget().DrawGeometry(batch, world, null, Width, Height, new StageStyle(GraphicsQuality.Medium, false, false));
                (float fx, float fy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
                return ForgeAnvilLayout.GetCloseButtonRect(fx, fy);
            default:
                HudWindowFrame frame = new(world, null, null!, batch, null!, null!, default, default, Width, Height, null, 0f, 1f);
                new RepairModalWidget().DrawGeometry(in frame, new RepairWindowState(), default, []);
                (float rx, float ry) = RepairLayout.Origin(Width, Height);
                return RepairLayout.CloseRect(rx, ry);
        }
    }
}

