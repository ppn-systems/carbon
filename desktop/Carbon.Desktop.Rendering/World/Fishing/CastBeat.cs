// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>A moment of a cast and how far it has come.</summary>
/// <param name="Moment">Which moment.</param>
/// <param name="Progress">0 to 1 of a moment that has an end.</param>
/// <param name="Age">Seconds since the moment's own start: the landing of a waiting float, the bite, the catch.</param>
internal readonly record struct CastBeat(CastMoment Moment, float Progress, float Age);
