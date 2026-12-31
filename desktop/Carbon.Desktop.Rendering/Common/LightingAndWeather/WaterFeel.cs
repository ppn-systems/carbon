// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Common.LightingAndWeather;

/// <summary>What the settings leave of the water's motion and marks.</summary>
/// <param name="Still">Reduced motion: rings, bubbles and glints stand still at half strength.</param>
/// <param name="NoFlashes">Reduced flashes: nothing glints.</param>
/// <param name="Plain">The Low preset: the water line and the tint only.</param>
internal readonly record struct WaterFeel(bool Still = false, bool NoFlashes = false, bool Plain = false);
