// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.World.Actors.Clouds;

namespace Carbon.App.Rendering.World.Actors;

/// <summary>The moment the figures of a frame are drawn at.</summary>
/// <param name="Feel">The player's impact settings.</param>
/// <param name="Time">The animation clock.</param>
/// <param name="Plain">Whether the Low preset draws less.</param>
/// <param name="IsNight">Whether it is night.</param>
/// <param name="Downed">Whether the own character is drawn downed for a preview.</param>
/// <param name="Light">The light of the hour, which a flyer's cloud takes.</param>
internal readonly record struct DrawMoment(
    ImpactFeelOptions Feel, float Time, bool Plain = false, bool IsNight = false, bool Downed = false, CloudLight Light = CloudLight.Day);
