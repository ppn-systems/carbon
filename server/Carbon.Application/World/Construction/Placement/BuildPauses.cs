// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Replication;
using Carbon.Maps.Building.Placement;

namespace Carbon.Application.World.Construction.Placement;

/// <summary>
/// Tells a builder once why their work stands still: the reasons that last until the builder does something about them.
/// Walking away and somebody standing in the frame pass by themselves and are not told. Called only under the world lock.
/// </summary>
internal sealed class BuildPauses(OutboundTickBuffer outbound)
{
    /// <summary>
    /// Gets whether a refusal only holds the job up: the builder walked away, still lacks materials or a tool, or someone
    /// stands in the frame. Any other refusal ends it.
    /// </summary>
    public static bool Holds(BuildOutcomeCode code) =>
        code is BuildOutcomeCode.OutOfReach or BuildOutcomeCode.BlockedByEntity || Lasts(code);

    /// <summary>The builder's work stood still for <paramref name="code"/> in this tick.</summary>
    public void Note(BuildJob job, ulong connectionId, BuildOutcomeCode code)
    {
        if (Lasts(code) &&
            job.Told.TryNote(job.TileX, job.TileY, code))
        {
            this.Refuse(connectionId, code);
        }
    }

    /// <summary>Refuses a placement nobody waits for an answer to.</summary>
    public void Refuse(ulong connectionId, BuildOutcomeCode code) =>
        outbound.Pending.BuildRefusals.Add((connectionId, BuildMutationOutcome.Fail(code).ToOpStatus()));

    // What lasts until the builder does something about it is told.
    private static bool Lasts(BuildOutcomeCode code) => code is BuildOutcomeCode.MaterialsNotDelivered or BuildOutcomeCode.ToolTierTooLow;
}
