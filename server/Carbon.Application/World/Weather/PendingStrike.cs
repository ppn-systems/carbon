// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Application.World.Weather;

/// <summary>A warned lightning strike that has not landed yet (ADR-091 D4).</summary>
internal readonly record struct PendingStrike(Vector2 Position, ulong StrikeTick);
