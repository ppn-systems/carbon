// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players.Activities;

namespace Carbon.Application.World.Players.Ports;

/// <summary>The builder's work, as a released connection ends it. Call under the world lock.</summary>
internal interface IBuildEnd
{
    /// <summary>Ends the job.</summary>
    void End(BuildJob job);
}
