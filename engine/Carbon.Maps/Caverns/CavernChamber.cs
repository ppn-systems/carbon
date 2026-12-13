// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Caverns;

internal readonly record struct CavernChamber(
    float LocalX,
    float LocalY,
    float RadiusX,
    float RadiusY,
    float CosRot,
    float SinRot,
    CavernChamberKind Kind);
