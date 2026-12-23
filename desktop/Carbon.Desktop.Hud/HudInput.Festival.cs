// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Festivals;

namespace Carbon.Desktop.Hud;

public sealed partial class HudInput
{
    /// <summary>Handles a click while the festival shop is open (ADR-109).</summary>
    public bool HandleFestivalClick(IWorldReadModel world, IGameplayController controller, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(controller);
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (!_state.IsVisible || !_state.ShowFestivalModal || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        Graphics.Batching.Common.RectangleF panel = FestivalWindowLayout.Panel(viewportWidth, viewportHeight);
        if (!panel.Contains(mousePos) || FestivalWindowLayout.Close(in panel).Contains(mousePos))
        {
            _state.ShowFestivalModal = false;
            return true;
        }

        uint item = FestivalShopWidget.HitTest(world.Festivals.Get(world.Season.Season), in panel, mousePos);
        if (item != 0U)
        {
            _ = controller.TrySeasonExchange(_state.FestivalKeeperNetworkId, (ushort)item);
        }

        return true;
    }
}
