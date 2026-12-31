// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Rift.Rewards;
using Carbon.Application.World.Treasure;

namespace Carbon.Application.World.Persistence.Handover;

/// <summary>
/// What characters earned that a store apart from their bag does not hold yet: a hunt (ADR-088) or a rift's day count
/// (ADR-106). A bag must not be saved before it.
/// </summary>
internal sealed class UnstoredEarnings(TreasureHuntLedger hunts, RiftLedger rifts)
{
    /// <summary>Gets whether something of the character is not stored yet. Call under the world lock.</summary>
    public bool Has(Guid characterId) => hunts.HasUnsavedHuntLocked(characterId) || rifts.IsUnsaved(characterId);

    /// <summary>Takes what a save is about to store. Call under the world lock, in the world's save turn.</summary>
    public Collected CollectLocked() => new(hunts.CollectLocked(), rifts.UnsavedIds(), rifts);

    /// <summary>The hunts and the day counts that waited when a save was collected.</summary>
    internal sealed record Collected(TreasureHuntLedger.Batch Hunts, HashSet<Guid> Rifts, RiftLedger Counts)
    {
        public bool Has(Guid characterId) => this.Rifts.Contains(characterId) || this.Hunts.HasHuntOf(characterId);

        /// <summary>
        /// Adds those whose hunt or day count is still not stored. Call once both were tried, under the world lock.
        /// </summary>
        /// <param name="unstored">Where they are added.</param>
        /// <param name="huntsLost">Whether the hunts could not be stored.</param>
        public void AddUnstored(ISet<Guid> unstored, bool huntsLost)
        {
            if (huntsLost)
            {
                foreach (TreasureHuntLedger.Write write in this.Hunts.Writes)
                {
                    if (write.Waits)
                    {
                        _ = unstored.Add(write.CharacterId);
                    }
                }
            }

            foreach (Guid id in this.Rifts)
            {
                if (this.Counts.IsUnsaved(id))
                {
                    _ = unstored.Add(id);
                }
            }
        }
    }
}
