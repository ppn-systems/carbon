// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Construction.Jobs;
using Carbon.Application.World.Farming.Plots;
using Carbon.Application.World.Players;
using Carbon.Application.World.Smelting;
using Carbon.Application.World.Storage;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Construction;

/// <summary>
/// What follows a change of a piece or a site, one method for each event: its chunks are saved, the plots follow, the
/// players near see it, a bar is cleared and the chests and furnaces hear of it. Call under the world lock.
/// </summary>
internal sealed class PieceChanges(
    ConstructionFeed feed,
    ChestSpill chests,
    FurnaceSpill furnaces,
    StructureCompletion completion,
    BuiltPlots? plots)
{
    /// <summary>
    /// A piece stands where none did: finished by work, placed at once or rebuilt. <paramref name="bar"/> names the piece
    /// whose progress bar is cleared, and <paramref name="builder"/> is the player whose work finished it.
    /// </summary>
    /// <param name="result">The footprint of the piece.</param>
    /// <param name="built">The kind that now stands.</param>
    /// <param name="bar">What the cleared bar was told of, or null when nobody saw one.</param>
    /// <param name="builder">The player who built it, when a player's work did.</param>
    /// <param name="followPlots">Whether the plots follow; a rebuilt ruin may keep them waiting.</param>
    public void Came(
        in BuildMutationOutcome result,
        StructureKind built,
        (StructureKind Type, StructureRotation Rotation)? bar,
        PlayerState? builder,
        bool followPlots = true)
    {
        this.Save(in result, followPlots);
        feed.StructureChanges(in result);
        if (bar is { } shown)
        {
            feed.Change(result.Footprint.AnchorX, result.Footprint.AnchorY, shown.Type, shown.Rotation, ConstructionStage.Removed, result.Footprint.Width, result.Footprint.Height, 1f, isDeconstruction: false);
        }

        completion.OnCompletedLocked(result.Footprint.AnchorX, result.Footprint.AnchorY, built, builder);
    }

    /// <summary>Pieces changed where they stand: repaired, marked, or placed as far as their site allows.</summary>
    public void Changed(in BuildMutationOutcome result)
    {
        this.Save(in result);
        feed.StructureChanges(in result);
    }

    /// <summary>A piece the world owns is whole again.</summary>
    public void Mended(int tileX, int tileY)
    {
        feed.MarkTileDirty(tileX, tileY);
        feed.Tile(tileX, tileY);
    }

    /// <summary>A site or the work on a piece changed: nothing new is to be seen on the tiles.</summary>
    public void Touched(in BuildMutationOutcome result) => this.Save(in result);

    /// <summary>A piece was struck; one that fell is gone.</summary>
    public void Damaged(in BuildMutationOutcome result)
    {
        if (result.Stage == ConstructionStage.Removed)
        {
            // Clears a deconstruction bar that may be showing on the destroyed structure.
            this.Gone(in result, (StructureKind.None, 0f), damaged: true);
            return;
        }

        this.Save(in result);
        feed.StructureChanges(in result, isDamaged: true);
    }

    /// <summary>A piece is gone. <paramref name="bar"/> names the deconstruction bar to clear, when one may be showing.</summary>
    public void Gone(in BuildMutationOutcome result, (StructureKind Type, float Progress)? bar = null, bool damaged = false)
    {
        this.Save(in result);
        feed.StructureChanges(in result, damaged);
        if (bar is { } shown)
        {
            feed.Change(result.Footprint.AnchorX, result.Footprint.AnchorY, shown.Type, StructureRotation.North, ConstructionStage.Removed, result.Footprint.Width, result.Footprint.Height, shown.Progress, isDeconstruction: true);
        }

        foreach ((int x, int y) in result.Footprint)
        {
            chests.OnStructureRemovedLocked(x, y);
            furnaces.OnStructureRemovedLocked(x, y);
        }
    }

    /// <summary>A site was given up. Save its chunks with <see cref="Touched"/> once the orders are settled.</summary>
    public void SiteGone(in BuildMutationOutcome result, StructureKind type) =>
        feed.Change(result.Footprint.AnchorX, result.Footprint.AnchorY, type, StructureRotation.North, ConstructionStage.Removed, result.Footprint.Width, result.Footprint.Height, 0f, isDeconstruction: false);

    /// <summary>What lies on a site changed; no tile and no plot changed with it.</summary>
    public void SiteSettled(int anchorX, int anchorY) => feed.MarkTileDirty(anchorX, anchorY);

    /// <summary>A door that stood open when the world was saved is closed at the start, before anyone is told of tiles.</summary>
    public void DoorClosedAtStart(int tileX, int tileY) => feed.MarkTileDirty(tileX, tileY);

    /// <summary>A door opened or closed.</summary>
    public void DoorMoved(int tileX, int tileY)
    {
        feed.MarkTileDirty(tileX, tileY);
        feed.Tile(tileX, tileY);
    }

    private void Save(in BuildMutationOutcome result, bool followPlots = true)
    {
        feed.MarkFootprintDirty(in result);
        if (followPlots)
        {
            Footprint footprint = result.Footprint;
            plots?.Follow(footprint.AnchorX, footprint.AnchorY, footprint.Width, footprint.Height);
        }
    }
}
