// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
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

    private PlayerTradeView? _view;

    /// <summary>Gets what the open window shows, or <see langword="null"/> while it is closed.</summary>
    public PlayerTradeView? Trade => this.IsOpen ? _view : null;

    /// <summary>Gets what the window draws: kept after it closed until its closing animation is over.</summary>
    public PlayerTradeView? Displayed => _view;

    /// <summary>Shows <paramref name="view"/> in the window, opening it, or closes it for <see langword="null"/>.</summary>
    public void Show(PlayerTradeView? view)
    {
        if (view is null)
        {
            this.Registry.Close(this);
            return;
        }

        _view = view;
        this.Registry.Open(this);
    }

    internal override void OnFadeEnded() => _view = null;

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        if (this.Displayed is PlayerTradeView trade)
        {
            _widget.Render(in f, trade, state.FrameTime, state.PointerDown);
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => PlayerTradeLayout.For(width, height).Close.Contains(mouse);

    internal override bool Contains(Vector2 mouse, int width, int height) => PlayerTradeLayout.For(width, height).Window.Contains(mouse);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        PlayerTradeLayout layout = PlayerTradeLayout.For(width, height);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            targets.Add(layout.Bag.SlotRect(i));
        }

        for (int i = 0; i < PlayerTradeLayout.OfferLines; i++)
        {
            targets.Add(layout.Offer(mine: true).SlotRect(i));
        }

        for (int i = 0; i < PlayerTradeLayout.GoldChipCount; i++)
        {
            targets.Add(layout.GoldChip(i));
        }

        targets.Add(layout.Button(PlayerTradeTarget.Lock));
        targets.Add(layout.Button(PlayerTradeTarget.Confirm));
        targets.Add(layout.Button(PlayerTradeTarget.Cancel));
        targets.Add(layout.Close);
    }
}
