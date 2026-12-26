// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Desktop.Hud.Bounties;
using Carbon.Desktop.Hud.Elements;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The Daily Bounty Board window (ADR-077).</summary>
public sealed class BountyBoardWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly BountyBoardModalWidget _widget = new();

    internal BountyBoardWindow(HudSurface surface) => _surface = surface;

    /// <summary>Gets the tile of the bounty board the window was opened at.</summary>
    public (int TileX, int TileY) BoardTile { get; private set; }

    /// <summary>Opens the window at the board on a tile.</summary>
    public void Open(int tileX, int tileY)
    {
        this.BoardTile = (tileX, tileY);
        this.Registry.Open(this);
    }

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);
        _widget.Render(f.SpriteBatch, f.Geometry, f.Skin, f.Font, f.ScreenProj, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, _surface.State.PointerDown, this.BoardTile);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        (float ox, float oy) = BountyBoardLayout.Origin(width, height);
        return BountyBoardLayout.CloseRect(ox, oy).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => BountyBoardLayout.Contains(mouse, width, height);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        (float ox, float oy) = BountyBoardLayout.Origin(width, height);
        for (int i = 0; i < BountyBoardLayout.MaxSlots; i++)
        {
            targets.Add(BountyBoardLayout.ActionRect(BountyBoardLayout.CardRect(ox, oy, i)));
        }

        targets.Add(BountyBoardLayout.CloseRect(ox, oy));
    }
}
