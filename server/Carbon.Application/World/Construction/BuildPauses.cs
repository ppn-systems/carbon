// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Maps.Building.Placement;

namespace Carbon.Application.World.Construction;

/// <summary>
/// Tells a builder once why their work stands still: the reasons that last until the builder does something about them.
/// Walking away and somebody standing in the frame pass by themselves and are not told. Called only under the world lock.
/// </summary>
internal sealed class BuildPauses(OutboundTickBuffer outbound)
{
    /// <summary>The builder's work stood still for <paramref name="code"/> in this tick.</summary>
    public void Note(BuildJob job, ulong connectionId, BuildOutcomeCode code)
    {
        if (code is BuildOutcomeCode.MaterialsNotDelivered or BuildOutcomeCode.ToolTierTooLow &&
            job.Told.TryNote(job.TileX, job.TileY, code))
        {
            this.Refuse(connectionId, BuildMutationOutcome.Fail(code).ToOpStatus());
        }
    }

    /// <summary>Refuses a placement nobody waits for an answer to.</summary>
    public void Refuse(ulong connectionId, OpStatus status) => outbound.Pending.BuildRefusals.Add((connectionId, status));
}
