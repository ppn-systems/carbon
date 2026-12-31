// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>A card at the top centre that the toasts make room for.</summary>
internal interface ITopBanner
{
    /// <summary>Gets the bottom edge of the card as it is drawn now, or <c>0</c> while it is hidden.</summary>
    float GetVisibleBottom(IWorldReadModel world);
}
