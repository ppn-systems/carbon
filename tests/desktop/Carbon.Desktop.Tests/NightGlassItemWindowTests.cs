// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.Economy.PlayerTrade;
using Carbon.Desktop.Hud.Economy.Repair;
using Carbon.Desktop.Hud.Economy.Smelting;
using Carbon.Desktop.Hud.Economy.Storage;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Containers;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Close crosses, tooltip anchoring and pressed labels of the item windows (docs/art/hud-ui.md).</summary>
public sealed class NightGlassItemWindowTests : IAsyncDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly HudUiState _state = new();
    private readonly HudOverlayRenderer _hud;

    public NightGlassItemWindowTests() =>
        _hud = new HudOverlayRenderer(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), _state);

    public ValueTask DisposeAsync()
    {
        _hud.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public void ChestCloseCross_IsHitWhereItIsDrawn()
    {
        ChestLayout layout = ChestLayout.For(Width, Height);
        RectangleF drawn = UiWindowFrame.CloseRect(layout.Window);

        layout.HitTest(Center(drawn), out _).Should().Be(ChestTarget.Close);
        layout.HitTest(new Vector2(drawn.Right - 1f, drawn.Y + 1f), out _).Should().Be(ChestTarget.Close);
    }

    [Fact]
    public void FurnaceCloseCross_IsHitWhereItIsDrawn()
    {
        FurnaceLayout layout = FurnaceLayout.For(Width, Height);
        RectangleF drawn = UiWindowFrame.CloseRect(layout.Window);

        layout.HitTest(Center(drawn), out _).Should().Be(FurnaceTarget.Close);
        layout.HitTest(new Vector2(drawn.Right - 1f, drawn.Y + 1f), out _).Should().Be(FurnaceTarget.Close);
    }

    [Fact]
    public void PlayerTradeCloseCross_IsHitWhereItIsDrawn()
    {
        PlayerTradeLayout layout = PlayerTradeLayout.For(Width, Height);
        RectangleF drawn = UiWindowFrame.CloseRect(layout.Window);

        layout.HitTest(Center(drawn), out _).Should().Be(PlayerTradeTarget.Cancel);
        layout.HitTest(new Vector2(drawn.Right - 1f, drawn.Y + 1f), out _).Should().Be(PlayerTradeTarget.Cancel);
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
        _hud.State.Windows.Open(_hud.PlayerWindow);
        _hud.PlayerWindow.ActiveTab = PlayerModalTab.Crafting;
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(Width, Height);
        Vector2 cross = Center(UiWindowFrame.CloseRect(new RectangleF(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH), layout.Scale));

        _hud.State.Windows.Current!.HitCloseButton(cross, Width, Height).Should().BeTrue();
        IWorldSession session = QuietWorld.For<IWorldSession>();
        HudWindowInput press = new(cross, Width, Height, LeftPressed: true);
        _hud.Input.DeliverInput(session, in press);

        session.ReceivedCalls().Concat(session.Building.ReceivedCalls()).Concat(session.Bag.ReceivedCalls())
            .Concat(session.Growth.ReceivedCalls())
            .Should().NotContain(call => call.GetMethodInfo().Name.StartsWith("Try", System.StringComparison.Ordinal));
        _hud.PlayerWindow.IsOpen.Should().BeFalse();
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
        PlayerTradeLayout layout = PlayerTradeLayout.For(width, height);
        RectangleF partner = layout.OfferCard(mine: false);
        List<RectangleF> anchors = [];
        for (int i = 0; i < 9; i++)
        {
            anchors.Add(layout.Offer(mine: true).SlotRect(i));
            anchors.Add(layout.Offer(mine: false).SlotRect(i));
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            anchors.Add(layout.Bag.SlotRect(i));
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
        string folder = Path.Combine(DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory), "desktop", "Carbon.Desktop.Hud", "Economy", "Trade");

        foreach (string file in Directory.GetFiles(folder, "*.cs"))
        {
            File.ReadAllText(file).Should().NotContain("DrawOutlinedString(").And.NotContain("new ColorRgba(").And.NotContain("ColorRgba s_", Path.GetFileName(file));
        }
    }

    private static Vector2 Center(RectangleF r) => new(r.X + (r.Width * 0.5f), r.Y + (r.Height * 0.5f));

    private static bool Overlap(RectangleF a, RectangleF b) =>
        a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;
}
