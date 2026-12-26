// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Streaming;

/// <summary>Which corner of a raised tile is cut away at 45°.</summary>
internal enum ChamferSide : byte
{
    /// <summary>No corner is cut.</summary>
    None = 0,

    /// <summary>The southwest corner.</summary>
    Southwest = 1,

    /// <summary>The southeast corner.</summary>
    Southeast = 2,
}
