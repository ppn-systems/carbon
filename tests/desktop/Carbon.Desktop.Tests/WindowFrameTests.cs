// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.Economy.Repair;
using Carbon.Desktop.Hud.Economy.Trade;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Containers;
using FluentAssertions;
using NSubstitute;
using Xunit;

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
        _hud = new HudOverlayRenderer(_session, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), _state);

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
        Vector2 close = this.OpenInventoryAndGetCloseCenter();

        _hud.State.Windows.Current!.HitCloseButton(close, Width, Height).Should().BeTrue();
        HudWindowInput click = new(close, Width, Height, LeftPressed: true, LeftHeld: true);
        _hud.Input.DeliverInput(in click);

        _hud.PlayerWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void InventoryCloseButton_WhileCarryingAnItem_IsInsideTheWindowSoNothingIsDropped()
    {
        Vector2 close = this.OpenInventoryAndGetCloseCenter();
        _hud.InventoryTab.CarriedSlot = PlayerInventoryLayout.BackpackStart;

        _hud.InventoryTab.IsOverBag(close, Width, Height).Should().BeTrue();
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
                new CraftingModalWidget(world, world, world, world, new ItemCardFactory(world, world)).DrawGeometry(batch, null, Width, Height);
                PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(Width, Height);
                return UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout));
            case "forge":
                ForgeAnvilModalWidget forge = new(world, world, new ItemCardFactory(world, world));
                HudWindowFrame window0 = new(null, null!, batch, null!, null!, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, null, 0f, 1f);
                ForgeFrame drawn = forge.Frame(in window0, pointerDown: false, reduceFlashes: false, GraphicsQuality.Medium);
                forge.DrawGeometry(in drawn);
                (float fx, float fy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
                return ForgeAnvilLayout.GetCloseButtonRect(fx, fy);
            default:
                HudWindowFrame frame = new(null, null!, batch, null!, null!, default, default, Width, Height, null, 0f, 1f);
                new RepairModalWidget(world, new ItemCardFactory(world, world)).DrawGeometry(in frame, new RepairWindowState(), default, []);
                (float rx, float ry) = RepairLayout.Origin(Width, Height);
                return RepairLayout.CloseRect(rx, ry);
        }
    }
}

