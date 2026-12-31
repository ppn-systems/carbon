// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using System.Numerics;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Economy.Auction.Selling;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.ItemCells.Stage;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Economy.Auction;

/// <summary>
/// The stage at the head of the pane, with the one thing that is chosen, bought or for sale on it, its name below in the
/// colour of its rarity. It swells when something was just bought or listed.
/// </summary>
internal sealed class AuctionStage(IHudDisplay surface, IWorldInventoryView inventory)
{
    private const float ThingSize = 72f;

    private readonly ThingStage _stage = new();
    private int _shown;
    private ItemCellState _thing;
    private string _name = string.Empty;

    /// <summary>Takes what stands on the stage this frame.</summary>
    public void Read(in HudWindowFrame f, in ItemSlot item, string name, AuctionDone done)
    {
        ArgumentNullException.ThrowIfNull(done);
        _thing = ItemCellState.Of(inventory.Items.Rules, in item);
        _name = name;
        if (done.Shown && done.Serial != _shown)
        {
            _shown = done.Serial;
            _stage.Arrive(f.AnimTime);
        }
    }

    public static void DrawSkin(in HudWindowFrame f, in AuctionLayout layout) =>
        ThingStage.DrawWell(f.SpriteBatch, f.Skin, layout.Stage);

    public void DrawIcons(in HudWindowFrame f, in AuctionLayout layout)
    {
        if (_thing.Empty)
        {
            return;
        }

        RectangleF stage = layout.Stage;
        ThingStageStyle style = ThingStageStyle.Of(in f, surface.Settings.Display, surface.QualityInUse);
        _stage.DrawThing(
            f.Geometry, f.Art, in _thing, in stage, new Vector2(stage.Center.X, stage.Y + MathF.Round(stage.Height * 0.46f)), ThingSize,
            f.AnimTime, in style);
    }

    public void DrawText(in HudWindowFrame f, in AuctionLayout layout)
    {
        if (_thing.Empty)
        {
            return;
        }

        RectangleF stage = layout.Stage;
        ColorRgba color = _thing.Rarity.A > 0 ? _thing.Rarity : UiPalette.TextPrimary;
        RectangleF line = new(stage.X, stage.Bottom + 8f, stage.Width, 22f);
        AuctionWords.Fitted(in f, _name, in line, color);
    }
}
