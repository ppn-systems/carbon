// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Application.World.Players.Activities;

/// <summary>A soak in a hot spring as the server counts it (ADR-213 D3).</summary>
/// <param name="Origin">Where the bather stood when the count began.</param>
/// <param name="EndTick">The tick the soak is done at.</param>
/// <param name="IsDone">Whether it has been given; the next one starts after the bather moves or is struck.</param>
internal readonly record struct SpringSoak(Vector2 Origin, ulong EndTick, bool IsDone);
