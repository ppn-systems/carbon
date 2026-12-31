// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Economy.Storage;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Windows.Storage;

/// <summary>The guild vault window (ADR-085).</summary>
public sealed class GuildVaultWindow : HudServerWindow<GuildVaultContents>
{
    private readonly HudSurface _surface;
    private readonly ItemCardPopup _card = new();
    private readonly GuildVaultModalWidget _widget = new();

    private readonly ToastFeedWidget _toasts;
    private readonly GuildVaultGestures _gestures;

    private readonly ISocialSession _social;
    private readonly IWorldInventoryView _inventory;
    private readonly IWorldTerrainView _terrain;

    internal GuildVaultWindow(HudSurface surface, ToastFeedWidget toasts, TimeProvider time,
        ISocialSession social, IWorldInventoryView inventory, IWorldTerrainView terrain)
    {
        _surface = surface;
        _social = social;
        _inventory = inventory;
        _terrain = terrain;
        _toasts = toasts;
        _gestures = new GuildVaultGestures(this, time);
    }

    /// <summary>Gets the window's own state.</summary>
    public GuildVaultViewState View { get; } = new();

    internal override bool IsCarryingStack => this.View.DragBagSlot >= 0 || this.View.DragVaultSlot >= 0;

    internal override int FocusPage => (this.View.ShowLog ? 1 : 0) | (this.View.ConfirmDonate >= 0 ? 2 : 0);

    internal override bool KeepsUnsentContent => true;

    internal override void Follow(IWorldSession session, float dt)
    {
        GuildVaultResult refusal = _social.Vault.TryTakeRefusal();
        if (refusal != GuildVaultResult.Ok)
        {
            _toasts.Push(GuildVaultText.Refusal(refusal), NoticeTone.Warning);
        }
    }

    internal override GuildVaultContents? Active(IWorldSession session) => _social.Vault.Active;

    internal override void Dismiss(IWorldSession session) => _social.Vault.Close();

    internal override bool IsInReach(IWorldSession session, GuildVaultContents view) =>
        GuildVaultChest.TryGet(_terrain.WorldId, out int tileX, out int tileY) && StationWindowReach.CanStillReach(_terrain, tileX, tileY);

    internal override void Followed(IWorldSession session, GuildVaultContents? active)
    {
        if (active is null)
        {
            _gestures.Reset();
            this.View.Reset();
        }
    }

    internal override void HandleInput(IWorldSession session, in HudWindowInput input)
    {
        if (this.Content is GuildVaultContents vault)
        {
            _gestures.Handle(_inventory, _social, vault, in input);
        }
    }

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        if (this.Displayed is GuildVaultContents vault)
        {
            _widget.Render(in f, vault, this.View, state.PointerDown);
            GuildVaultViewState view = this.View;
            if (!view.ShowLog && view.DragBagSlot < 0 && view.DragVaultSlot < 0 && f.Mouse is { } mouse &&
                GuildVaultModalWidget.TryGetHovered(mouse, vault, f.World, f.ViewportWidth, f.ViewportHeight, out ItemSlot item, out RectangleF anchor, out int bagSlot))
            {
                _card.Render(f.CardSurface, in item, in anchor, bagSlot);
            }
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => GuildVaultLayout.For(width, height).Close.Contains(mouse);

    internal override bool Contains(Vector2 mouse, int width, int height) => GuildVaultLayout.For(width, height).Window.Contains(mouse);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        GuildVaultLayout layout = GuildVaultLayout.For(width, height);
        if (this.View.ConfirmDonate >= 0)
        {
            targets.Add(layout.Confirm);
            targets.Add(layout.Cancel);
        }
        else
        {
            for (int i = 0; i < GuildVaultLayout.DonateButtons; i++)
            {
                targets.Add(layout.Donate(i));
            }
        }

        targets.Add(layout.Tab(0));
        targets.Add(layout.Tab(1));
        targets.Add(layout.Close);
    }
}
