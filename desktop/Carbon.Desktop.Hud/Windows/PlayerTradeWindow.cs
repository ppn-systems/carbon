// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.PlayerTrade;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The player-to-player trade window (ADR-059).</summary>
public sealed class PlayerTradeWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly PlayerTradeModalWidget _widget = new();

    internal PlayerTradeWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.PlayerTrade;

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        if (state.DisplayedPlayerTrade is PlayerTradeView trade)
        {
            _widget.Render(f.SpriteBatch, f.Geometry, f.Skin, f.Fonts, f.Art, f.ScreenProj, f.World, trade, f.ViewportWidth, f.ViewportHeight, f.Mouse, state.FrameTime, f.TransitionAlpha, state.PointerDown, f.AnimTime, f.Quality);
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        (float ox, float oy) = PlayerTradeLayout.Origin(width, height);
        return PlayerTradeLayout.CloseRect(ox, oy).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => PlayerTradeLayout.Contains(mouse, width, height);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        (float ox, float oy) = PlayerTradeLayout.Origin(width, height);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            targets.Add(PlayerTradeLayout.BagRect(ox, oy, i));
        }

        for (int i = 0; i < PlayerTradeLayout.OfferColumns * PlayerTradeLayout.OfferColumns; i++)
        {
            targets.Add(PlayerTradeLayout.OfferRect(ox, oy, mine: true, i));
        }

        for (int i = 0; i < PlayerTradeLayout.GoldChipCount; i++)
        {
            targets.Add(PlayerTradeLayout.GoldChipRect(ox, oy, i));
        }

        targets.Add(PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Lock));
        targets.Add(PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Confirm));
        targets.Add(PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Cancel));
        targets.Add(PlayerTradeLayout.CloseRect(ox, oy));
    }
}
