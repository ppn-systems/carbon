// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common.Seasons;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Activities.Festivals;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Ui.Skin;
using Carbon.Economy.Seasons;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Windows.Stations;

/// <summary>The festival keeper's shop (ADR-109).</summary>
public sealed class FestivalWindow : HudWindow
{
    // Shift asks for this many at once, as at the trader.
    private const ushort BulkBuy = 5;

    private readonly HudSurface _surface;
    private readonly FestivalShopWidget _widget = new();

    // How many goods the running festival sells, which the window is as tall as.
    private int _rows;

    private readonly ISeasonSession _season;
    private readonly IWorldTerrainView _terrain;

    internal FestivalWindow(HudSurface surface,
        ISeasonSession season, IWorldTerrainView terrain)
    {
        _surface = surface;
        _season = season;
        _terrain = terrain;
    }

    internal override bool TakesPointerOnly => true;

    /// <summary>Gets the network id of the festival keeper whose shop is open (ADR-109).</summary>
    public ulong KeeperNetworkId { get; private set; }

    /// <summary>Gets how many times the shop has been opened.</summary>
    public int Visit { get; private set; }

    /// <summary>Closes every window and opens the shop.</summary>
    public void Open(ulong keeperNetworkId)
    {
        this.Registry.CloseAll();
        this.KeeperNetworkId = keeperNetworkId;
        this.Visit++;
        this.Registry.Open(this);
    }

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(UiPalette.Scrim.A);
        _rows = Offers(_season.Festivals, _season.View.Season);
        _widget.Render(in f, _surface.State.PointerDown, this.Visit);
    }

    internal override bool StaysOpen(IWorldSession session) => StationNpcReach.IsWithin(_terrain, this.KeeperNetworkId);

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        RectangleF panel = FestivalWindowLayout.Panel(width, height, _rows);
        return FestivalWindowLayout.Close(in panel).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => FestivalWindowLayout.Panel(width, height, _rows).Contains(mouse);

    internal override bool HandlePointer(IWorldSession session, in HudWindowInput p)
    {
        _rows = Offers(_season.Festivals, _season.View.Season);
        RectangleF panel = FestivalWindowLayout.Panel(p.ViewportWidth, p.ViewportHeight, _rows);
        if (!panel.Contains(p.Mouse) || FestivalWindowLayout.Close(in panel).Contains(p.Mouse))
        {
            this.Registry.Close(this);
            return true;
        }

        uint item = FestivalShopWidget.HitTest(_season.Festivals.Get(_season.View.Season), in panel, p.Mouse);
        if (item != 0U)
        {
            _ = _season.TryExchange(this.KeeperNetworkId, (ushort)item, p.Shift ? BulkBuy : (ushort)1);
        }

        return true;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        _rows = Offers(_season.Festivals, _season.View.Season);
        RectangleF panel = FestivalWindowLayout.Panel(width, height, _rows);
        for (int i = 0; i < _rows; i++)
        {
            RectangleF row = FestivalWindowLayout.Row(in panel, i);
            targets.Add(FestivalWindowLayout.Buy(in row));
        }

        targets.Add(FestivalWindowLayout.Close(in panel));
    }

    private static int Offers(FestivalCatalog festivals, SeasonKind season) =>
        Math.Min(festivals.Get(season)?.Offers.Length ?? 0, FestivalWindowLayout.MaxRows);
}
