// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Settings;

namespace Carbon.Desktop.Hud.Common;

/// <summary>What a window reads of how the HUD shows itself this frame.</summary>
/// <remarks>
/// No move was right: the surface that answers stands with the elements it draws, above the windows that read it.
/// </remarks>
internal interface IHudDisplay
{
    /// <summary>Gets the player's settings.</summary>
    UiSettings Settings { get; }

    /// <summary>Gets the graphics quality the HUD draws with now.</summary>
    GraphicsQuality QualityInUse { get; }

    /// <summary>Gets whether the current world is a singleplayer world.</summary>
    bool IsOwnWorld { get; }
}
