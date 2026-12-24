// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Hosting;

/// <summary>Tells whether rain or a storm is over this world. Call under the world lock.</summary>
internal interface IRain
{
    bool IsRaining { get; }
}
