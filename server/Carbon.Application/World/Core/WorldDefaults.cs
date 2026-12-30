// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Core;

/// <summary>Sizes of the world that the features and the players share.</summary>
internal static class WorldDefaults
{
    /// <summary>Chunks streamed around each player, on each axis (the client requests the same ring).</summary>
    internal const int StreamChunkRadius = 2;

    /// <summary>The collision radius of a body that gives none of its own.</summary>
    internal const float DefaultEntityRadius = 7f;
}
