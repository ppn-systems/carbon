// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Common;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>The moment the figures of a frame are drawn at.</summary>
/// <param name="Feel">The player's impact settings.</param>
/// <param name="Time">The animation clock.</param>
/// <param name="Plain">Whether the Low preset draws less.</param>
/// <param name="IsNight">Whether it is night.</param>
/// <param name="Downed">Whether the own character is drawn downed for a preview.</param>
internal readonly record struct DrawMoment(
    ImpactFeelOptions Feel, float Time, bool Plain = false, bool IsNight = false, bool Downed = false);
