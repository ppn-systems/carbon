// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Tooltips;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Storage;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The guild vault window (ADR-085).</summary>
public sealed class GuildVaultWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly ItemCard _card = new();

    internal GuildVaultWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.GuildVault;

    internal override int FocusPage => _surface.State.GuildVaultView.ShowLog ? 1 : 0;

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        if (state.DisplayedGuildVault is GuildVaultContents vault)
        {
            GuildVaultModalWidget.Render(f.SpriteBatch, f.Geometry, f.Skin, f.Font, f.Art, f.ScreenProj, f.World, vault, state.GuildVaultView, f.ViewportWidth, f.ViewportHeight, f.Mouse, f.TransitionAlpha, state.PointerDown);
            GuildVaultViewState view = state.GuildVaultView;
            if (!view.ShowLog && view.DragBagSlot < 0 && view.DragVaultSlot < 0 && f.Mouse is { } mouse &&
                GuildVaultModalWidget.TryGetHovered(mouse, vault, f.World, f.ViewportWidth, f.ViewportHeight, out ItemSlot item, out RectangleF anchor, out int bagSlot))
            {
                (float ox, float oy) = GuildVaultLayout.Origin(f.ViewportWidth, f.ViewportHeight);
                RectangleF window = new(ox, oy, GuildVaultLayout.PanelW, GuildVaultLayout.PanelH);
                _card.Render(f.SpriteBatch, f.Geometry, f.Fonts, f.ScreenProj, f.World, in item, in anchor, in window, f.ViewportWidth, f.ViewportHeight, bagSlot);
            }
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        (float ox, float oy) = GuildVaultLayout.Origin(width, height);
        return GuildVaultLayout.CloseRect(ox, oy).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => GuildVaultLayout.Contains(mouse, width, height);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        (float ox, float oy) = GuildVaultLayout.Origin(width, height);
        for (int i = 0; i < GuildVaultLayout.DonateButtons; i++)
        {
            targets.Add(GuildVaultLayout.DonateRect(ox, oy, i));
        }

        targets.Add(GuildVaultLayout.TabRect(ox, oy, 0));
        targets.Add(GuildVaultLayout.TabRect(ox, oy, 1));
        targets.Add(GuildVaultLayout.CloseRect(ox, oy));
    }
}
