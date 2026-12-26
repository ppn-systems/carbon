// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Storage;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The guild vault window (ADR-085).</summary>
public sealed class GuildVaultWindow : HudViewWindow<GuildVaultContents>
{
    private readonly HudSurface _surface;
    private readonly ItemCardPopup _card = new();
    private readonly GuildVaultModalWidget _widget = new();

    internal GuildVaultWindow(HudSurface surface) => _surface = surface;

    /// <summary>Gets the window's own state.</summary>
    public GuildVaultViewState View { get; } = new();

    internal override bool IsCarryingStack => this.View.DragBagSlot >= 0 || this.View.DragVaultSlot >= 0;

    internal override int FocusPage => (this.View.ShowLog ? 1 : 0) | (this.View.ConfirmDonate >= 0 ? 2 : 0);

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
                _card.Render(in f, in item, in anchor, bagSlot);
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
