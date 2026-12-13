// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Maps.Caverns;

internal readonly record struct CavernTunnel(
    Vector2 Start,
    Vector2 Control,
    Vector2 End,
    float HalfWidth);
