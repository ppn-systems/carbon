// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Props;

/// <summary>Damaged or hovered natural prop marker projected to screen space for durability bars.</summary>
internal readonly record struct DamagedPropOverlayMarker(Vector2 WorldPos, float Current, float Max, bool IsMineral, float Alpha = 1f);
