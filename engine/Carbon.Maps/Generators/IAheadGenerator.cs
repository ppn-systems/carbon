// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Generators;

/// <summary>A generator that prepares ground ahead of the walker on background workers (ADR-114, ADR-214, ADR-227).</summary>
internal interface IAheadGenerator : IWorldGenerator
{
    /// <summary>Resolves what the chunks about to load around a centre will ask for, in the background.</summary>
    void PrewarmSites(int centerChunkX, int centerChunkY, int chunkRadius, ulong stream);

    /// <summary>Runs work that only samples this world on the background workers. Dropped once they are stopped.</summary>
    /// <param name="work">The work. It takes no world lock.</param>
    void RunAhead(Action work);

    /// <summary>Stops the background builds on shutdown.</summary>
    /// <param name="timeout">How long to wait for running builds.</param>
    /// <returns><see langword="true"/> if every build finished within <paramref name="timeout"/>.</returns>
    bool StopBackgroundBuilds(TimeSpan timeout);
}
