// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Construction.Materials;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;

namespace Carbon.Application.World.Construction.Damage;

/// <summary>Blows of players and monsters on completed pieces. Call under the world lock.</summary>
internal sealed class StructureStrikes(
    StructureRights rights,
    BuildAuthority authority, RaidGroundStrikes ground, MaterialDrops drops, PieceChanges changes, BuildingGrid buildings)
{
    /// <summary>
    /// Damages a structure by a player's tool strike and drops a fraction of its materials when it is destroyed. A piece
    /// the player may not change is refused and left as it was (ADR-136 D2); so is a tile a base defence battle holds.
    /// The blow is judged here, once; a blow without damage (too weak a tool) is judged all the same.
    /// </summary>
    /// <returns><see cref="BuildOutcomeCode.PermissionDenied"/> or <see cref="BuildOutcomeCode.ProtectedSettlement"/> when refused.</returns>
    public BuildOutcomeCode ByPlayer(in BuildActor actor, int tileX, int tileY, float damage, bool dropRefund = true)
    {
        BuildOutcomeCode right = rights.JudgeBlow(actor, tileX, tileY);
        if (right != BuildOutcomeCode.Ok || damage <= 0f)
        {
            return right;
        }

        IMaterialSink sink = dropRefund ? drops.At(tileX, tileY) : NoDrops.Instance;
        if (!ground.TryStrike(tileX, tileY, damage, sink, out BuildMutationOutcome result))
        {
            return BuildOutcomeCode.Ok;
        }

        this.Tell(in result);
        return result.Code;
    }

    /// <summary>
    /// Damages a piece a rule of the world has opened to the blow (ADR-205 D5); nothing is dropped. The caller judged.
    /// </summary>
    public bool ByWorldRule(int tileX, int tileY, float damage)
    {
        if (!ground.TryStrike(tileX, tileY, damage, NoDrops.Instance, out BuildMutationOutcome result))
        {
            return false;
        }

        this.Tell(in result);
        return result.IsSuccess;
    }

    /// <summary>Makes a world-owned piece whole again (ADR-205 D5); nothing happens to a whole or a fallen one.</summary>
    public void MendByWorldRule(int tileX, int tileY)
    {
        if (buildings.RepairStructure(tileX, tileY, float.MaxValue, out _))
        {
            changes.Mended(tileX, tileY);
        }
    }

    /// <summary>
    /// Inflicts monster siege or trap trigger damage against a player structure; generated faction settlement structures
    /// are always skipped with <see cref="BuildOutcomeCode.ProtectedSettlement"/> (ADR-046 D4).
    /// </summary>
    public BuildOutcomeCode ByMonster(int tileX, int tileY, float damage)
    {
        if (authority.IsFactionProtected(tileX, tileY))
        {
            return BuildOutcomeCode.ProtectedSettlement;
        }

        if (!ground.TryStrike(tileX, tileY, damage, drops.At(tileX, tileY), out BuildMutationOutcome result))
        {
            return BuildOutcomeCode.PermissionDenied;
        }

        this.Tell(in result);
        return result.Code;
    }

    private void Tell(in BuildMutationOutcome result)
    {
        if (result.IsSuccess)
        {
            changes.Damaged(in result);
        }
    }
}
