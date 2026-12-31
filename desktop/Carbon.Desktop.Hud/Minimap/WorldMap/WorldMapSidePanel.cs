// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// Where the panel over the right of the map is: the chosen pin or death marker above, the saved pins below. It is as tall as
/// what it holds and it is not there when there is nothing to show; lying over the map, it never moves the view.
/// </summary>
internal readonly struct WorldMapSidePanel
{
    public const float Width = 240f;
    public const float RowHeight = 32f;
    public const float RowPitch = 36f;

    private const float Pad = 10f;
    private const float ListHeadHeight = 30f;
    private const float PinInspectorHeight = 142f;
    private const float DeathInspectorHeight = 92f;
    private const float ButtonHeight = 28f;

    private WorldMapSidePanel(in WorldMapLayout layout, WorldMapInspectorKind kind, ScrollRange range)
    {
        this.Kind = kind;
        float x = layout.MapViewport.Right - UiMetrics.Space2 - Width;
        float y = layout.MapViewport.Y + UiMetrics.Space2;
        float inspector = kind switch
        {
            WorldMapInspectorKind.Pin => PinInspectorHeight,
            WorldMapInspectorKind.Death => DeathInspectorHeight,
            WorldMapInspectorKind.None or _ => 0f,
        };
        this.Inspector = new RectangleF(x, y, Width, inspector);
        float room = layout.MapStatusStrip.Y - UiMetrics.Space2 - this.Inspector.Bottom - ListHeadHeight - Pad;
        range.Resize(range.Total, UiRowList.Fitting(room, RowHeight, RowPitch));
        int drawn = Math.Min(range.Visible, range.Total); // A short list makes a short panel.
        float rows = drawn > 0 ? ListHeadHeight + (drawn * RowPitch) - (RowPitch - RowHeight) + Pad : 0f;
        this.ListHead = new RectangleF(x, this.Inspector.Bottom, Width, drawn > 0 ? ListHeadHeight : 0f);
        float rowWidth = Width - (Pad * 2f) - (range.IsScrollable ? UiScrollBar.Width + UiMetrics.Space1 : 0f);
        this.List = new UiRowList(new RectangleF(x + Pad, this.ListHead.Bottom, rowWidth, MathF.Max(0f, rows - ListHeadHeight - Pad)), RowHeight, RowPitch, range);
        this.ScrollTrack = range.IsScrollable
            ? new RectangleF(x + Width - Pad - UiScrollBar.Width, this.List.Bounds.Y, UiScrollBar.Width, this.List.Bounds.Height)
            : default;
        float height = inspector + rows;
        this.Bounds = height > 0f ? new RectangleF(x, y, Width, height) : default;
    }

    public WorldMapInspectorKind Kind { get; }

    /// <summary>Gets the whole panel; empty when there is nothing to show.</summary>
    public RectangleF Bounds { get; }

    public RectangleF Inspector { get; }

    public RectangleF ListHead { get; }

    public UiRowList List { get; }

    public RectangleF ScrollTrack { get; }

    public RectangleF NameField => this.Kind == WorldMapInspectorKind.Pin
        ? new RectangleF(this.Inspector.X + Pad, this.Inspector.Y + 30f, Width - (Pad * 2f), UiTextField.Height)
        : default;

    public RectangleF TrackButton
    {
        get
        {
            float half = MathF.Floor((Width - (Pad * 2f) - 6f) * 0.5f);
            return this.Kind == WorldMapInspectorKind.None
                ? default
                : new RectangleF(this.Inspector.X + Pad, this.Inspector.Bottom - Pad - ButtonHeight, half, ButtonHeight);
        }
    }

    public RectangleF DeleteButton
    {
        get
        {
            RectangleF track = this.TrackButton;
            return track.Width <= 0f ? default : new RectangleF(track.Right + 6f, track.Y, this.Inspector.Right - Pad - track.Right - 6f, track.Height);
        }
    }

    public RectangleF IconButton(int index)
    {
        if (this.Kind != WorldMapInspectorKind.Pin)
        {
            return default;
        }

        float step = (Width - (Pad * 2f) - ButtonHeight) / (WorldMapLayout.PinIconCount - 1);
        return new RectangleF(MathF.Floor(this.Inspector.X + Pad + (index * step)), this.Inspector.Y + 66f, ButtonHeight, ButtonHeight);
    }

    /// <summary>Gets the cross that deletes the pin of a list row.</summary>
    public static RectangleF RowDelete(in RectangleF row) => new(row.Right - 28f, row.Y + 4f, 24f, 24f);

    /// <summary>Lays the panel out for what <paramref name="pins"/> and <paramref name="way"/> hold and <paramref name="state"/> has chosen.</summary>
    public static WorldMapSidePanel For(in WorldMapLayout layout, MapPins pins, WayMarker way, WorldMapUiState state)
    {
        ArgumentNullException.ThrowIfNull(pins);
        ArgumentNullException.ThrowIfNull(way);
        ArgumentNullException.ThrowIfNull(state);
        WorldMapInspectorKind kind = state.SelectedPinId != 0 && pins.Find(state.SelectedPinId) is not null ? WorldMapInspectorKind.Pin
            : state.SelectedDeathMarker && way.LastDeathTile.HasValue ? WorldMapInspectorKind.Death
            : WorldMapInspectorKind.None;
        state.PinList.Resize(pins.Count + DeathRows(way), state.PinList.Visible);
        return new WorldMapSidePanel(in layout, kind, state.PinList);
    }

    /// <summary>Gets how many rows of the list come before the pins: the death marker's, when there is one.</summary>
    public static int DeathRows(WayMarker way) => way.LastDeathTile.HasValue ? 1 : 0;
}
