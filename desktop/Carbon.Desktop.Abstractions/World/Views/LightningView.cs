// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Abstractions.World.Views;

/// <summary>One lightning strike the server warned of (ADR-091): its spot and the time left until it lands.</summary>
/// <param name="Position">World position of the strike.</param>
/// <param name="SecondsToStrike">Seconds until the strike; negative once it has landed.</param>
public readonly record struct LightningView(Vector2 Position, float SecondsToStrike);
