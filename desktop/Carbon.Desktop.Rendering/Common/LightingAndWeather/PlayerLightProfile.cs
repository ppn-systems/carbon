// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Common.LightingAndWeather;

/// <summary>
/// Resolved per-frame lighting profile for the local player from held hotbar item, accessory slots, and night-vision status.
/// </summary>
/// <param name="Radius">Effective point-light radius in world units.</param>
/// <param name="Color">Light tint color.</param>
/// <param name="Intensity">Base light intensity multiplier.</param>
/// <param name="Flicker">Whether the light source has subtle flame flicker (e.g. hand torch).</param>
/// <param name="HasNightVision">Whether status effect <c>18</c> (<c>night_vision</c>) is active.</param>
internal readonly record struct PlayerLightProfile(
    float Radius,
    ColorRgba Color,
    float Intensity,
    bool Flicker,
    bool HasNightVision);
