// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Festivals;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The festival keeper's shop (ADR-109).</summary>
public sealed class FestivalWindow : HudWindow
{
    // Shift asks for this many at once, as at the trader.
    private const ushort BulkBuy = 5;

    private readonly HudSurface _surface;
    private readonly FestivalShopWidget _widget = new();

    internal FestivalWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.Festival;

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);
        _widget.Render(f.SpriteBatch, f.Geometry, f.Skin, f.Font, f.Art, f.ScreenProj, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, _surface.State.PointerDown, _surface.State.FestivalVisit);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        RectangleF panel = FestivalWindowLayout.Panel(width, height);
        return FestivalWindowLayout.Close(in panel).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => FestivalWindowLayout.Contains(mouse, width, height);

    internal override bool HandlePointer(in HudPointer p)
    {
        RectangleF panel = FestivalWindowLayout.Panel(p.ViewportWidth, p.ViewportHeight);
        if (!panel.Contains(p.Mouse) || FestivalWindowLayout.Close(in panel).Contains(p.Mouse))
        {
            _surface.State.ShowFestivalModal = false;
            return true;
        }

        uint item = FestivalShopWidget.HitTest(p.World.Festivals.Get(p.World.Season.Season), in panel, p.Mouse);
        if (item != 0U)
        {
            _ = p.Controller.TrySeasonExchange(_surface.State.FestivalKeeperNetworkId, (ushort)item, p.Shift ? BulkBuy : (ushort)1);
        }

        return true;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        RectangleF panel = FestivalWindowLayout.Panel(width, height);
        int offers = world.Festivals.Get(world.Season.Season)?.Offers.Length ?? 0;
        for (int i = 0; i < offers && i < FestivalWindowLayout.MaxRows; i++)
        {
            RectangleF row = FestivalWindowLayout.Row(in panel, i);
            targets.Add(FestivalWindowLayout.Buy(in row));
        }

        targets.Add(FestivalWindowLayout.Close(in panel));
    }
}
