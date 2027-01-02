// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Application.World.Props;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Construction.Damage;

/// <summary>
/// The tick's tool swing when it hit no monster: strikes the prop at the aim point, else the first prop in three probes
/// ahead of the player, and lets tools damage structures. Called only under the world lock.
/// </summary>
internal sealed class PropSwing
{
    private readonly WorldSimulation _simulation;
    private readonly PropSwingTarget _target;
    private readonly PropBlow _blow;
    private readonly PropChangeNotice _notice;
    private readonly StructureBlowService _structureBlows;

    /// <summary>Initializes a new instance of the <see cref="PropSwing"/> class.</summary>
    /// <param name="simulation">The world simulation that holds the players.</param>
    /// <param name="target">What a swing can meet.</param>
    /// <param name="blow">Strikes a prop and tells it.</param>
    /// <param name="notice">Tells a prop's change.</param>
    /// <param name="structureBlows">Damages structures.</param>
    public PropSwing(
        WorldSimulation simulation,
        PropSwingTarget target,
        PropBlow blow,
        PropChangeNotice notice,
        StructureBlowService structureBlows)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _target = target ?? throw new ArgumentNullException(nameof(target));
        _blow = blow ?? throw new ArgumentNullException(nameof(blow));
        _notice = notice ?? throw new ArgumentNullException(nameof(notice));
        _structureBlows = structureBlows ?? throw new ArgumentNullException(nameof(structureBlows));
    }

    /// <summary>
    /// Swings at what the aim meets. When a prop resists the tool, clients are told its unchanged durability. With no prop,
    /// a structure at the aim point in reach and sight takes tool damage if the player may change it and the tool's tier
    /// allows; a player who may not is told its unchanged state (ADR-136 D2).
    /// </summary>
    public void SwingAtWorld(PlayerState state, Vector2 attackerPos, Vector2 aimDir, in ItemSlot heldSlot)
    {
        ArgumentNullException.ThrowIfNull(state);
        Span<(int X, int Y)> tiles = stackalloc (int X, int Y)[ToolReach.SwingTileCount];
        _target.CollectTiles(state, attackerPos, aimDir, tiles);

        int blockedTx = 0;
        int blockedTy = 0;
        MapProp blockedProp = default;
        bool hasBlocked = false;

        // A prop that resists at the aim point ends the search: the probes are for an aim that met nothing.
        for (int i = 0; i < tiles.Length && !hasBlocked; i++)
        {
            (int wx, int wy) = tiles[i];
            if (!_target.IsWithinReach(attackerPos, wx, wy))
            {
                continue;
            }

            MapProp localBlocked = default;
            (int X, int Y) struck = (wx, wy);
            if (this.TryStrikeAndTell(state, wx, wy, in heldSlot, ref struck, ref localBlocked))
            {
                return;
            }

            if (localBlocked.Type != MapPropKind.None)
            {
                (blockedTx, blockedTy) = struck;
                blockedProp = localBlocked;
                hasBlocked = true;
            }
        }

        if (hasBlocked)
        {
            _notice.Tell(blockedTx, blockedTy, blockedProp.Destructibility.CurrentDurability, isDestroyed: false, blockedProp.GrowthStage);
            return;
        }

        (int aimTx, int aimTy) = tiles[0];
        if (_target.TryGetStructure(state.Entity, aimTx, aimTy, out StructureTile structure))
        {
            _structureBlows.Strike(state, aimTx, aimTy, in structure, in heldSlot);
        }
    }

    // Returns false when there was no prop in reach or it resisted; one that resisted because of the tool is written to
    // tierBlockedProp.
    private bool TryStrikeAndTell(
        PlayerState state, int wx, int wy, in ItemSlot heldSlot, ref (int X, int Y) struck, ref MapProp tierBlockedProp)
    {
        if (!_simulation.Entities.IsAlive(state.Entity) ||
            !_simulation.Entities.HasTransform(state.Entity) ||
            !_target.IsWithinReach(_simulation.Entities.GetTransform(state.Entity).Position, wx, wy) ||
            !_target.TryFindStandingProp(wx, wy, out (int X, int Y) anchor, out MapProp existing))
        {
            return false;
        }

        struck = anchor;
        PropStrikeOutcome strike = _blow.Deal(state, anchor.X, anchor.Y, in existing, in heldSlot);
        if (!strike.Damaged)
        {
            if (existing.Type == MapPropKind.CrackedWall || strike.Evaluation.Outcome != ToolStrikeOutcome.Optimal ||
                strike.Evaluation.EffectiveTier < existing.Destructibility.HarvestTier)
            {
                tierBlockedProp = existing;
            }

            return false;
        }

        return true;
    }
}
