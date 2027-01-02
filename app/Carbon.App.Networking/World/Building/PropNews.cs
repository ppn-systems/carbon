// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Events;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.World.Chunks;
using Carbon.Maps.Data;

namespace Carbon.App.Networking.World.Building;

/// <summary>
/// The server's news of a prop: changes it in the client's map and says what a blow did to it. Runs under the world lock.
/// </summary>
/// <param name="world">The replicated world.</param>
/// <param name="feedback">Where the impact goes.</param>
internal sealed class PropNews(ReplicatedWorld world, SessionFeedback feedback)
{
    private readonly ReplicatedWorld _world = world ?? throw new ArgumentNullException(nameof(world));
    private readonly SessionFeedback _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));

    /// <summary>Takes the news.</summary>
    /// <returns>The impact of it, or <see langword="null"/> when nothing struck the prop.</returns>
    public PropImpactEvent? ApplyLocked(in WorldInboxEvent news)
    {
        (int tileX, int tileY, bool isDestroyed) = (news.TileX, news.TileY, news.IsDestroyed);
        if (!_world.ChunkWorld!.PropEdits.Received.TrySetPropStateAt(
            tileX, tileY, news.Durability, isDestroyed, news.GrowthStage, out MapProp previous, out MapProp updated))
        {
            return null;
        }

        // The terrain mesh draws no prop, and the map draws only a tree's canopy: a hit that keeps it dirties nothing.
        if (ShowsCanopy(in previous) != ShowsCanopy(in updated))
        {
            _world.Changed.AddMap(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY));
        }

        if (previous.Type == MapPropKind.CrackedWall && updated.Destructibility.IsDestroyed && !previous.Destructibility.IsDestroyed &&
            ChamberReveal.Near(_world.ChunkWorld, tileX, tileY) is { } chamber)
        {
            ChamberReveal.Queue(_world.Changed, chamber);
        }

        // ADR-040: a felled tree becomes a stump (it breaks like a destroyed prop); planting or growth skips hit VFX.
        bool felled = updated.GrowthStage == TreeGrowthStage.Stump && previous.GrowthStage != TreeGrowthStage.Stump;
        bool appearedOrRevived = previous.Type == MapPropKind.None || (!isDestroyed && previous.Destructibility.IsDestroyed);
        if (appearedOrRevived || (!felled && updated.GrowthStage != previous.GrowthStage))
        {
            return null;
        }

        isDestroyed |= felled;
        float prevDur = previous.Destructibility.CurrentDurability;
        float nextDur = felled ? 0f : updated.Destructibility.CurrentDurability;
        float damageDealt = MathF.Max(0f, prevDur - nextDur);
        bool wasTierBlocked = !isDestroyed && damageDealt <= 0.01f && previous.Destructibility.IsDestructible;

        PropImpactEvent impact = new(
            tileX,
            tileY,
            updated.WorldPosition,
            updated.Type,
            updated.Category,
            damageDealt,
            nextDur,
            updated.Destructibility.MaxDurability,
            updated.Destructibility.HarvestTier,
            isDestroyed,
            wasTierBlocked,
            previous);
        _feedback.PropImpacts.Add(impact);
        return impact;
    }

    private static bool ShowsCanopy(in MapProp prop) => MapProp.IsTree(prop.Type) && prop.HasCanopy;
}
