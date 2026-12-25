// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Hosting;

/// <summary>The network ids of a world, each given once, in the order they are asked for. Called under the world lock.</summary>
/// <param name="after">The first id given is the one after this.</param>
internal sealed class NetworkIds(ulong after)
{
    /// <summary>The id given last, or the start when none was.</summary>
    public ulong Last { get; private set; } = after;

    public ulong Next() => ++this.Last;
}
