// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Construction;

/// <summary>
/// What construction tells the world: the chunks it changed, and the pushes about tiles and sites to the players near
/// them. Called only under the world lock.
/// </summary>
internal sealed class ConstructionFeed(
    ConstructionEngine building,
    ChunkWorld2D chunkWorld,
    OutboundTickBuffer outbound,
    HashSet<long> dirtyChunks,
    Func<int, int, (int Offset, int Count)> appendTileRecipients,
    Action<int, int, int, int> footprintChanged)
{
    /// <summary>Marks the chunk of a tile for the next save.</summary>
    public void MarkTileDirty(int tileX, int tileY) =>
        _ = dirtyChunks.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY)));

    /// <summary>Marks every chunk of a changed footprint for the next save and says that it changed.</summary>
    public void MarkFootprintDirty(in BuildMutationOutcome result, bool follow = true)
    {
        Footprint footprint = result.Footprint;
        int width = Math.Max(1, footprint.Width);
        int height = Math.Max(1, footprint.Height);
        int lastChunkX = Chunk2D.ToChunkCoord(footprint.AnchorX + width - 1);
        int lastChunkY = Chunk2D.ToChunkCoord(footprint.AnchorY + height - 1);
        for (int chunkY = Chunk2D.ToChunkCoord(result.Footprint.AnchorY); chunkY <= lastChunkY; chunkY++)
        {
            for (int chunkX = Chunk2D.ToChunkCoord(result.Footprint.AnchorX); chunkX <= lastChunkX; chunkX++)
            {
                _ = dirtyChunks.Add(Chunk2D.PackKey(chunkX, chunkY));
            }
        }

        if (follow)
        {
            footprintChanged(footprint.AnchorX, footprint.AnchorY, footprint.Width, footprint.Height);
        }
    }

    /// <summary>Sends the state of one tile to the players near it.</summary>
    public void Tile(int tileX, int tileY, bool isDamaged = false)
    {
        (int offset, int count) = appendTileRecipients(tileX, tileY);
        if (count > 0)
        {
            outbound.Pending.StructureChanges.Add(OutboundStructureChange.Of(chunkWorld.Buildings, offset, count, tileX, tileY, isDamaged));
        }
    }

    /// <summary>Sends the state of every tile of a footprint.</summary>
    public void StructureChanges(in BuildMutationOutcome result, bool isDamaged = false)
    {
        foreach ((int x, int y) in result.Footprint)
        {
            this.Tile(x, y, isDamaged);
        }
    }

    /// <summary>Pushes the site's stage and progress when the stage changed or progress crossed a 10% step.</summary>
    public void SiteProgress(BuildJob job, int tileX, int tileY, bool force)
    {
        if (!building.Ledger.TryGetSiteAt(tileX, tileY, out int ax, out int ay, out ConstructionSite site) ||
            !building.Catalog.TryGet(site.Type, out StructureDefinition definition))
        {
            return;
        }

        float progress = definition.WorkAmount > 0f ? site.WorkDone / definition.WorkAmount : 0f;
        int bucket = (int)(progress * 10f);
        if (!force && bucket == job.LastPushedBucket && site.Stage == job.LastPushedStage)
        {
            return;
        }

        job.LastPushedBucket = bucket;
        job.LastPushedStage = site.Stage;
        this.Change(ax, ay, site.Type, site.Rotation, site.Stage, site.Footprint.Width, site.Footprint.Height, progress, isDeconstruction: false);
    }

    /// <summary>Pushes the stage and progress of a site nobody works on.</summary>
    public void SiteState(int tileX, int tileY)
    {
        if (building.Ledger.TryGetSiteAt(tileX, tileY, out int ax, out int ay, out ConstructionSite site) &&
            building.Catalog.TryGet(site.Type, out StructureDefinition definition))
        {
            float progress = definition.WorkAmount > 0f ? site.WorkDone / definition.WorkAmount : 0f;
            this.Change(ax, ay, site.Type, site.Rotation, site.Stage, site.Footprint.Width, site.Footprint.Height, progress, isDeconstruction: false);
        }
    }

    /// <summary>Pushes the progress of taking a structure down, in 10% steps.</summary>
    public void DeconstructionProgress(BuildJob job, in BuildMutationOutcome result, StructureKind type)
    {
        int bucket = (int)(result.Progress * 10f);
        if (bucket == job.LastPushedBucket && job.LastPushedStage == ConstructionStage.Complete)
        {
            return;
        }

        job.LastPushedBucket = bucket;
        job.LastPushedStage = ConstructionStage.Complete;
        StructureRotation rotation = building.Ledger.TryGetRecord(result.Footprint.AnchorX, result.Footprint.AnchorY, out StructureRecord record)
            ? record.Rotation
            : StructureRotation.North;
        this.Change(result.Footprint.AnchorX, result.Footprint.AnchorY, type, rotation, ConstructionStage.Complete, result.Footprint.Width, result.Footprint.Height, result.Progress, isDeconstruction: true);
    }

    /// <summary>Pushes one construction change to the players near its anchor.</summary>
    public void Change(
        int anchorX,
        int anchorY,
        StructureKind type,
        StructureRotation rotation,
        ConstructionStage stage,
        int width,
        int height,
        float progress,
        bool isDeconstruction)
    {
        (int offset, int count) = appendTileRecipients(anchorX, anchorY);
        if (count == 0)
        {
            return;
        }

        outbound.Pending.ConstructionChanges.Add(new OutboundConstructionChange(
            offset,
            count,
            anchorX,
            anchorY,
            (byte)type,
            (byte)rotation,
            (byte)stage,
            (byte)(Math.Clamp(width, 1, 15) | (Math.Clamp(height, 1, 15) << 4)),
            Math.Clamp(progress, 0f, 1f),
            isDeconstruction));
    }
}
