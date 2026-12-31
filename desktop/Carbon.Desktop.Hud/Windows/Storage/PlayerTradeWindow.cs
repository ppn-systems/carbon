// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Economy.PlayerTrade;
using Carbon.Desktop.Hud.Elements;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Windows.Storage;

/// <summary>The player-to-player trade window (ADR-059).</summary>
public sealed class PlayerTradeWindow : HudViewWindow<PlayerTradeView>
{
    private readonly HudSurface _surface;
    private readonly PlayerTradeModalWidget _widget = new();

    private readonly PlayerTradeGestures _gestures;
    private readonly LockPause _lockPause;
    private bool _shown;
    private uint? _cancelledAtDeath;

    private readonly IPlayerTradeSession _trade;
    private readonly IWorldEconomyView _economy;
    private readonly IWorldInventoryView _inventory;

    internal PlayerTradeWindow(HudSurface surface, TimeProvider time,
        IPlayerTradeSession trade, IWorldEconomyView economy, IWorldInventoryView inventory)
    {
        _surface = surface;
        _trade = trade;
        _economy = economy;
        _inventory = inventory;
        _lockPause = new LockPause(time);
        _gestures = new PlayerTradeGestures(this, surface.State, _lockPause, time, cue => this.SfxCue?.Invoke(cue));
    }

    /// <summary>Raised for the moments of a trade the hand makes (ADR-059 D10).</summary>
    public event Action<PlayerTradeSfxCue>? SfxCue;

    /// <summary>Gets the trade or request the server holds, as of the last frame; a trade the window gave up is not held.</summary>
    public PlayerTradeView? Held { get; private set; }

    internal override bool ServesSoloWorld => false;

    // A window the HUD closed (Escape, another window) cancels the trade; an open trade takes the place of any window.
    internal override void Sync(IWorldSession session, float dt)
    {
        PlayerTradeView? active = _trade.Active;
        if (_shown && this.Content is null && active is { IsWindowOpen: true })
        {
            _ = _trade.TryCancel(active);
            active = null;
        }

        if (active is { IsWindowOpen: true })
        {
            if (this.Content is null && this.Registry.HasOpen)
            {
                this.Registry.CloseAll();
            }

            this.Show(active);
            _lockPause.Watch(active);
        }
        else
        {
            this.Show(null);
        }

        _shown = this.Content is not null;
        this.Held = active;
    }

    // A trade stays until the server answers, so the one cancelled is remembered and not cancelled again.
    internal override void LetGo(IWorldSession session)
    {
        PlayerTradeView? active = _trade.Active;
        if (active is null)
        {
            _cancelledAtDeath = null;
        }
        else if (active.IsWindowOpen && active.SessionId != _cancelledAtDeath && _trade.TryCancel(active))
        {
            _cancelledAtDeath = active.SessionId;
        }

        this.Show(null);
        _shown = false;
        this.Held = null;
    }

    internal override void HandleInput(IWorldSession session, in HudWindowInput input)
    {
        if (this.Content is PlayerTradeView trade && _gestures.Handle(_economy, _inventory, _trade, trade, in input))
        {
            _shown = false;
        }
    }

    /// <summary>Gets the open trade as it was last drawn: what a press in the window was aimed at.</summary>
    public PlayerTradeView? Drawn { get; private set; }

    internal override bool HoldsItsPlace => true;

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        this.Drawn = this.Displayed;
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
