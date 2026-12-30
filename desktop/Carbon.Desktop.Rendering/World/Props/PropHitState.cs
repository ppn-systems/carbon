// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Props;

/// <summary>What a prop still shows of its last blow.</summary>
/// <param name="ShakeTimer">Seconds left of its flash and motion.</param>
/// <param name="BarTimer">Seconds left of its durability bar.</param>
/// <param name="Away">-1 or 1: the side it was struck towards.</param>
internal readonly record struct PropHitState(float ShakeTimer, float BarTimer, int Away);
