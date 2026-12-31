// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Common;

namespace Carbon.Desktop.Rendering.Overlays.LootAndFishing;

/// <summary>What the frame adds to the drawing of a contest.</summary>
/// <param name="Time">Animation time in seconds.</param>
/// <param name="Dt">Seconds since the frame before.</param>
/// <param name="Feel">The player's comfort settings.</param>
/// <param name="Plain">Whether the preset is Low: still shapes only.</param>
internal readonly record struct FightMoment(float Time, float Dt, ImpactFeelOptions Feel, bool Plain);
