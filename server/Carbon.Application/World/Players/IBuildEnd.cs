// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players;

/// <summary>The builder's work, as a released connection ends it. Call under the world lock.</summary>
internal interface IBuildEnd
{
    /// <summary>Ends the job.</summary>
    void End(BuildJob job);
}
