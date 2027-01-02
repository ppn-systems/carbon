// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Rendering.World.Frame;

/// <summary>What stands at a depth.</summary>
internal enum DepthKind : byte
{
    Prop = 0,
    LocalEntity = 1,
    RemoteEntity = 2,
    DyingMonster = 3,
    FallingProp = 4,
    HouseLayer = 5,
    Lighthouse = 6,
    RuinPiece = 7,
}
