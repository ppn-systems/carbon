// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Actors.Mounts;

/// <summary>How a rider and their animal part or meet.</summary>
internal enum MountChangeKind : byte
{
    /// <summary>Getting on.</summary>
    Mount = 0,

    /// <summary>Getting off.</summary>
    Dismount = 1,

    /// <summary>Thrown off by a hit.</summary>
    Thrown = 2,
}
