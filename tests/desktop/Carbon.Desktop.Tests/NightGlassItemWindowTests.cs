// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.PlayerTrade;
using Carbon.Desktop.Hud.Repair;
using Carbon.Desktop.Hud.Smelting;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Tests;

/// <summary>Close crosses, tooltip anchoring and pressed labels of the item windows (docs/art/hud-ui.md).</summary>
public sealed class NightGlassItemWindowTests : IAsyncDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly HudUiState _state = new();
    private readonly HudOverlayRenderer _hud;

    public NightGlassItemWindowTests() =>
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), Substitute.For<IVectorArtLibrary>(), _state, uiSettings: new UiSettings());

    public ValueTask DisposeAsync()
    {
        _hud.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public void ChestCloseCross_IsHitWhereItIsDrawn()
    {
        (float ox, float oy) = ChestLayout.Origin(Width, Height, ChestLayout.SingleChestSlots);
        RectangleF drawn = UiWindowFrame.CloseRect(new RectangleF(ox, oy, ChestLayout.PanelW, 0f));

        ChestLayout.HitTest(Center(drawn), Width, Height, out _).Should().Be(ChestTarget.Close);
        ChestLayout.HitTest(new Vector2(drawn.Right - 1f, drawn.Y + 1f), Width, Height, out _).Should().Be(ChestTarget.Close);
    }

    [Fact]
    public void FurnaceCloseCross_IsHitWhereItIsDrawn()
    {
        (float ox, float oy) = FurnaceLayout.Origin(Width, Height);
        RectangleF drawn = UiWindowFrame.CloseRect(new RectangleF(ox, oy, FurnaceLayout.PanelW, FurnaceLayout.PanelH));

        FurnaceLayout.HitTest(Center(drawn), Width, Height, out _).Should().Be(FurnaceTarget.Close);
        FurnaceLayout.HitTest(new Vector2(drawn.Right - 1f, drawn.Y + 1f), Width, Height, out _).Should().Be(FurnaceTarget.Close);
    }

    [Fact]
    public void PlayerTradeCloseCross_IsHitWhereItIsDrawn()
    {
        (float ox, float oy) = PlayerTradeLayout.Origin(Width, Height);
        RectangleF drawn = UiWindowFrame.CloseRect(new RectangleF(ox, oy, PlayerTradeLayout.PanelW, PlayerTradeLayout.PanelH));

        PlayerTradeLayout.HitTest(Center(drawn), Width, Height, out _).Should().Be(PlayerTradeTarget.Cancel);
        PlayerTradeLayout.HitTest(new Vector2(drawn.Right - 1f, drawn.Y + 1f), Width, Height, out _).Should().Be(PlayerTradeTarget.Cancel);
    }

    [Fact]
    public void RepairAndForgeCloseCrosses_AreTheSharedOne()
    {
        RepairLayout.CloseRect(0f, 0f).Should().Be(UiWindowFrame.CloseRect(new RectangleF(0f, 0f, RepairLayout.PanelW, RepairLayout.PanelH)));
        ForgeAnvilLayout.GetCloseButtonRect(0f, 0f).Should().Be(UiWindowFrame.CloseRect(new RectangleF(0f, 0f, ForgeAnvilLayout.PanelW, ForgeAnvilLayout.PanelH)));
    }

    [Fact]
    public void CraftingCloseCross_Click_ClosesTheWindow()
    {
        _state.ShowPlayerModal = true;
        _state.ActivePlayerTab = PlayerModalTab.Crafting;
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(Width, Height);
        Vector2 cross = Center(UiWindowFrame.CloseRect(new RectangleF(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH), layout.Scale));

        _hud.Input.TryHitTestModalCloseButton(cross, Width, Height).Should().BeTrue();
        IGameplayController controller = Substitute.For<IGameplayController>();
        HudPointer pointer = new(
            Substitute.For<IWorldReadModel>(), controller, Substitute.For<ITraderSession>(),
            Substitute.For<ISocialSession>(), cross, Width, Height);
        _hud.Input.DeliverClick(in pointer).Should().BeTrue();

        controller.ReceivedCalls().Should().BeEmpty();
        _state.ShowPlayerModal.Should().BeFalse();
    }

    [Fact]
    public void Card_StandsBesideItsCellWithTheirTopsLevel()
    {
        RectangleF anchor = new(720f, 300f, 50f, 50f);

        RectangleF tip = CardPlacement.Place(new Vector2(200f, 120f), in anchor, Width, Height);

        tip.Top.Should().Be(anchor.Top);
        Overlap(tip, anchor).Should().BeFalse();
    }

    [Fact]
    public void Tooltip_NeverCoversItsAnchorOrTheOtherOffer_AndStaysOnScreen()
    {
        RectangleF offer = new(660f, 120f, 460f, 260f);
        Vector2 size = new(280f, 220f);
        for (float x = 110f; x <= 1110f; x += 50f)
        {
            for (float y = 50f; y <= 620f; y += 50f)
            {
                RectangleF anchor = new(x, y, 48f, 48f);
                if (Overlap(anchor, offer))
                {
                    continue;
                }

                RectangleF tip = CardPlacement.Place(size, in anchor, Width, Height, in offer);

                Overlap(tip, anchor).Should().BeFalse("anchor {0},{1}", x, y);
                Overlap(tip, offer).Should().BeFalse("anchor {0},{1}", x, y);
                tip.Left.Should().BeGreaterThanOrEqualTo(0f);
                tip.Top.Should().BeGreaterThanOrEqualTo(0f);
                tip.Right.Should().BeLessThanOrEqualTo(Width);
                tip.Bottom.Should().BeLessThanOrEqualTo(Height);
            }
        }
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1024, 600)]
    public void PlayerTradeTooltip_NeverCoversThePartnersOfferOrItsAnchor(int width, int height)
    {
        (float ox, float oy) = PlayerTradeLayout.Origin(width, height);
        RectangleF partner = PlayerTradeLayout.OfferCard(ox, oy, mine: false);
        List<RectangleF> anchors = [];
        for (int i = 0; i < 9; i++)
        {
            anchors.Add(PlayerTradeLayout.OfferRect(ox, oy, mine: true, i));
            anchors.Add(PlayerTradeLayout.OfferRect(ox, oy, mine: false, i));
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            anchors.Add(PlayerTradeLayout.BagRect(ox, oy, i));
        }

        foreach (RectangleF anchor in anchors)
        {
            foreach (float w in (float[])[300f, 420f])
            {
                foreach (float h in (float[])[110f, 220f, 300f])
                {
                    RectangleF tip = CardPlacement.Place(new Vector2(w, h), in anchor, width, height, in partner);

                    string at = $"anchor {anchor.X},{anchor.Y} size {w}x{h}";
                    Overlap(tip, partner).Should().BeFalse(at);
                    Overlap(tip, anchor).Should().BeFalse(at);
                    (tip.Left >= 0f && tip.Top >= 0f && tip.Right <= width && tip.Bottom <= height).Should().BeTrue(at);
                }
            }
        }
    }

    [Fact]
    public void PressedButtonLabel_MovesTwoUnitsDownWithTheFace()
    {
        RectangleF button = new(10f, 20f, 100f, 30f);

        UiButton.LabelRect(in button, UiButtonState.Pressed).Y.Should().Be(22f);
        UiButton.LabelRect(in button, UiButtonState.Hover).Should().Be(button);
    }

    [Fact]
    public void TradeWindow_DrawsStringsWithAWidthAndPaletteColoursOnly()
    {
        string source = File.ReadAllText(Path.Combine(DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory), "desktop", "Carbon.Desktop.Hud", "Trade", "TradeModalWidget.cs"));

        source.Should().NotContain("DrawOutlinedString(").And.NotContain("new ColorRgba(").And.NotContain("ColorRgba s_");
    }

    private static Vector2 Center(RectangleF r) => new(r.X + (r.Width * 0.5f), r.Y + (r.Height * 0.5f));

    private static bool Overlap(RectangleF a, RectangleF b) =>
        a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;
}
