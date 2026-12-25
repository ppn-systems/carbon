// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Application.World.Replication.Messages;
using Carbon.Items.Catalog.Tools;
using Carbon.Maps.Props.Growth;
using Carbon.Items.Harvesting;
using Carbon.Progression.Skills;

namespace Carbon.Application.World.Props;

/// <summary>
/// Harvesting natural props with tools (audit SOLID-1, extracted from <see cref="AuthoritativeWorld"/>): a strike wears the
/// tool, damages the prop (scheduling its regrowth from <c>props.json</c>, ADR-040; stone and ore never come back), marks
/// the chunk dirty and, when the prop breaks, drops its harvest and
/// grants experience. The tick's swing fallback also probes around the aim point, tells clients when a prop resisted the
/// tool, and lets tools damage structures. Called only under the world lock.
/// </summary>
internal sealed class PropHarvestService
{
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly float _tileSize;
    private readonly Func<MapPropKind, int, int, ulong> _regrowDelayTicks;
    private readonly Func<TreeGrowthRules> _treeRules;
    private readonly WorldTables _tables;
    private readonly int _tickRate;
    private readonly GameplayEntropy _entropy;
    private readonly IWorldClock _clock;
    private readonly GroundLootService _groundLoot;
    private readonly StructureBlowService _structureBlows;
    private readonly OutboundTickBuffer _outbound;
    private readonly HashSet<long> _dirtyChunks;
    private readonly Func<int, int, (int Offset, int Count)> _appendTileRecipients;
    private readonly Func<Entity, int, int, bool> _isInSight;
    private readonly ToolWearHandler _wearTool;
    private readonly Action<PlayerState, uint> _grantHarvestExperience;

    /// <summary>Gets or sets who hears a prop broken by a player outside Creative Mode (ADR-108).</summary>
    public Action<PlayerState, bool>? Harvested { get; set; }

    /// <summary>Gets or sets the harvest yield multiplier of a harvester (ADR-126 D11).</summary>
    public Func<PlayerState, float> YieldMultiplier { get; set; } = static _ => 1f;

    /// <summary>Initializes a new instance of the <see cref="PropHarvestService"/> class.</summary>
    public PropHarvestService(
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        float tileSize,
        Func<MapPropKind, int, int, ulong> regrowDelayTicks,
        Func<TreeGrowthRules> treeRules,
        WorldTables tables,
        int tickRate,
        GameplayEntropy entropy,
        IWorldClock clock,
        GroundLootService groundLoot,
        StructureBlowService structureBlows,
        OutboundTickBuffer outbound,
        HashSet<long> dirtyChunks,
        Func<int, int, (int Offset, int Count)> appendTileRecipients,
        Func<Entity, int, int, bool> isInSight,
        ToolWearHandler wearTool,
        Action<PlayerState, uint> grantHarvestExperience)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _tileSize = tileSize;
        _regrowDelayTicks = regrowDelayTicks ?? throw new ArgumentNullException(nameof(regrowDelayTicks));
        _treeRules = treeRules ?? throw new ArgumentNullException(nameof(treeRules));
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _tickRate = tickRate;
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _groundLoot = groundLoot ?? throw new ArgumentNullException(nameof(groundLoot));
        _structureBlows = structureBlows ?? throw new ArgumentNullException(nameof(structureBlows));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _dirtyChunks = dirtyChunks ?? throw new ArgumentNullException(nameof(dirtyChunks));
        _appendTileRecipients = appendTileRecipients ?? throw new ArgumentNullException(nameof(appendTileRecipients));
        _isInSight = isInSight ?? throw new ArgumentNullException(nameof(isInSight));
        _wearTool = wearTool ?? throw new ArgumentNullException(nameof(wearTool));
        _grantHarvestExperience = grantHarvestExperience ?? throw new ArgumentNullException(nameof(grantHarvestExperience));
    }

    /// <summary>Gets whether the tile's center is within a tool swing of <paramref name="playerPos"/> (<see cref="ToolReach"/>).</summary>
    public bool IsWithinHarvestRange(Vector2 playerPos, int tileX, int tileY) => ToolReach.IsWithin(playerPos, tileX, tileY, _tileSize);

    /// <summary>Gets the delta revision of the chunk holding the tile (0 when unmodified).</summary>
    public uint ChunkRevision(int tileX, int tileY) =>
        _chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) && delta is not null
            ? delta.Revision
            : 0U;

    /// <summary>
    /// Strikes <paramref name="existing"/> at the tile with the player's active tool: wears the tool (queuing the slot
    /// change when <paramref name="replicateToolWear"/>), damages the prop, marks its chunk dirty and, when it breaks,
    /// drops its harvest and grants experience. <paramref name="toolWear"/> receives the worn slot, if any.
    /// </summary>
    public PropStrikeOutcome Strike(
        PlayerState state,
        int tileX,
        int tileY,
        in MapProp existing,
        in ItemSlot heldSlot,
        bool replicateToolWear,
        out ItemSlot? toolWear)
    {
        ArgumentNullException.ThrowIfNull(state);
        bool isTree = MapProp.IsTree(existing.Type);
        if (state.IsCreative)
        {
            toolWear = null;
            PropStrikeEvaluation creative = PropToolRule.Creative;
            if (!_chunkWorld.TryDamagePropAt(tileX, tileY, creative.Damage, creative.EffectiveTier, respawnAtTick: 0UL, out MapProp creativeUpdated))
            {
                return new PropStrikeOutcome(false, existing, this.ChunkRevision(tileX, tileY), creative);
            }

            if (isTree && existing.GrowthStage == TreeGrowthStage.Mature && creativeUpdated.Destructibility.IsDestroyed)
            {
                if (_chunkWorld.TrySetTreeStageAt(tileX, tileY, TreeGrowthStage.Stump, creativeUpdated.Destructibility, nextStageTick: 0UL, out MapProp clearedTree))
                {
                    creativeUpdated = clearedTree;
                }
            }

            _ = _dirtyChunks.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY)));
            return new PropStrikeOutcome(true, creativeUpdated, this.ChunkRevision(tileX, tileY), creative);
        }

        ItemRules rules = _tables.ItemRules;

        TreeGrowthRules trees = _treeRules();
        ToolTargetKind targetKind = PropToolRule.TargetOf(existing.Category);
        PropStrikeEvaluation eval = PropToolRule.Evaluate(rules, trees, in heldSlot, in existing);

        float harvestDmg = eval.Damage * SkillMasteryPolicy.EvaluateHarvestMultiplier(rules, in heldSlot, state.Progression, targetKind);

        toolWear = null;
        if (eval.DurabilityLoss > 0f && _wearTool(state, in heldSlot, eval.DurabilityLoss, out ItemSlot degradedSlot))
        {
            toolWear = degradedSlot;
            if (replicateToolWear)
            {
                _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, state.Session.SelectedHotbarSlot, degradedSlot));
            }
        }

        // Trees do not respawn whole: a felled one becomes a stump below (ADR-040 D1).
        ulong regrowDelay = isTree ? 0UL : _regrowDelayTicks(existing.Type, tileX, tileY);
        ulong respawnAt = regrowDelay > 0UL ? _clock.CurrentTick + regrowDelay : 0UL;
        if (!_chunkWorld.TryDamagePropAt(tileX, tileY, harvestDmg, eval.EffectiveTier, respawnAt, out MapProp updated))
        {
            return new PropStrikeOutcome(false, existing, this.ChunkRevision(tileX, tileY), eval);
        }

        _ = _dirtyChunks.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY)));
        uint revision = this.ChunkRevision(tileX, tileY);
        if (updated.Destructibility.IsDestroyed)
        {
            BrokenProp broken = new(existing.Type, existing.GrowthStage, tileX, tileY);
            this.Harvested?.Invoke(state, PropYield.IsHarvest(in broken));
            if (isTree)
            {
                updated = this.LeaveWhatStands(tileX, tileY, in existing, in updated, trees);
                revision = this.ChunkRevision(tileX, tileY);
            }

            this.DropYield(state, rules, trees, broken);
        }

        return new PropStrikeOutcome(true, updated, revision, eval);
    }

    /// <summary>
    /// Whether a swing from <paramref name="attackerPos"/> towards <paramref name="aimDir"/> reaches something
    /// <see cref="SwingAtWorld"/> would strike: a standing destructible prop on the aimed or probed tiles, or a structure on
    /// the aimed tile. Changes nothing (ADR-033 amendment: only a swing that connects costs stamina).
    /// </summary>
    public bool HasStrikeTarget(PlayerState state, Vector2 attackerPos, Vector2 aimDir)
    {
        ArgumentNullException.ThrowIfNull(state);
        Span<(int X, int Y)> tiles = stackalloc (int X, int Y)[ToolReach.SwingTileCount];
        ToolReach.CollectSwingTiles(state.PendingAttackAim, attackerPos, aimDir, _tileSize, tiles);
        for (int i = 0; i < tiles.Length; i++)
        {
            if (this.IsStrikeableProp(attackerPos, tiles[i].X, tiles[i].Y))
            {
                return true;
            }
        }

        (int aimTx, int aimTy) = tiles[0];
        return _chunkWorld.Buildings.TryGetStructure(aimTx, aimTy, out StructureTile structure) &&
            structure.Type != StructureKind.None &&
            _isInSight(state.Entity, aimTx, aimTy);
    }

    /// <summary>
    /// A swing that hit no monster: strikes the prop at the aim point, else the first prop in three probes ahead of the
    /// player. When a prop resists the tool, clients are told its unchanged durability. With no prop, a structure at the
    /// aim point in reach and sight takes tool damage if the player may change it and the tool's tier allows; a player who
    /// may not is told its unchanged state (ADR-136 D2).
    /// </summary>
    public void SwingAtWorld(PlayerState state, Vector2 attackerPos, Vector2 aimDir, in ItemSlot heldSlot)
    {
        ArgumentNullException.ThrowIfNull(state);
        Span<(int X, int Y)> tiles = stackalloc (int X, int Y)[ToolReach.SwingTileCount];
        ToolReach.CollectSwingTiles(state.PendingAttackAim, attackerPos, aimDir, _tileSize, tiles);
        (int aimTx, int aimTy) = tiles[0];

        int blockedTx = 0;
        int blockedTy = 0;
        MapProp blockedProp = default;
        bool hasBlocked = false;

        // A prop that resists at the aim point ends the search: the probes are for an aim that met nothing.
        for (int i = 0; i < tiles.Length && !hasBlocked; i++)
        {
            (int wx, int wy) = tiles[i];
            if (!this.IsWithinHarvestRange(attackerPos, wx, wy))
            {
                continue;
            }

            MapProp localBlocked = default;
            if (this.TryStrikeAndQueue(state, wx, wy, in heldSlot, ref localBlocked))
            {
                return;
            }

            if (localBlocked.Type != MapPropKind.None)
            {
                blockedTx = wx;
                blockedTy = wy;
                blockedProp = localBlocked;
                hasBlocked = true;
            }
        }

        if (hasBlocked)
        {
            this.QueuePropChange(blockedTx, blockedTy, blockedProp.Destructibility.CurrentDurability, isDestroyed: false, blockedProp.GrowthStage);
            return;
        }

        if (_chunkWorld.Buildings.TryGetStructure(aimTx, aimTy, out StructureTile targetStruct) &&
            targetStruct.Type != StructureKind.None &&
            _isInSight(state.Entity, aimTx, aimTy))
        {
            _structureBlows.Strike(state, aimTx, aimTy, in targetStruct, in heldSlot);
        }
    }

    // A felled mature tree leaves a stump; a stump dug up or a smaller tree cut clears the tile.
    private MapProp LeaveWhatStands(int tileX, int tileY, in MapProp existing, in MapProp broken, TreeGrowthRules trees)
    {
        (TreeGrowthStage stage, PropDestructibility state, ulong growsAt) =
            trees.AfterBreaking(existing.Type, existing.GrowthStage, broken.Destructibility, _clock.CurrentTick, _tickRate);
        return _chunkWorld.TrySetTreeStageAt(tileX, tileY, stage, state, growsAt, out MapProp after) ? after : broken;
    }

    private void DropYield(PlayerState state, ItemRules rules, TreeGrowthRules trees, BrokenProp prop)
    {
        ulong tick = _clock.CurrentTick;
        Harvester harvester = new(
            state.Session.PlayerNetworkId,
            state.Enchants.Fraction(EnchantEffect.BonusYieldChancePercent),
            state.Enchants.Fraction(EnchantEffect.RareFindChancePercent),
            this.YieldMultiplier(state));
        Span<HarvestDrop> drops = stackalloc HarvestDrop[PropYield.MaxDrops];
        HarvestYield yield = PropYield.Resolve(rules, _tables.PropHarvest, trees, in prop, in harvester, _entropy.KeyAt(tick), tick, drops);

        Vector2 centre = new((prop.TileX + 0.5f) * _tileSize, (prop.TileY + 0.5f) * _tileSize);
        for (int i = 0; i < yield.DropCount; i++)
        {
            ItemSlot item = drops[i].Item;
            _groundLoot.Spawn(centre + drops[i].Offset, in item, fromProp: true);
        }

        if (yield.Experience > 0U)
        {
            _grantHarvestExperience(state, yield.Experience);
        }
    }

    private bool IsStrikeableProp(Vector2 attackerPos, int tileX, int tileY) =>
        this.IsWithinHarvestRange(attackerPos, tileX, tileY) &&
        _chunkWorld.TryGetPropAt(tileX, tileY, out MapProp prop) &&
        prop.Type != MapPropKind.None &&
        !prop.Destructibility.IsDestroyed &&
        prop.Destructibility.IsDestructible;

    /// <summary>
    /// Strikes the harvestable prop on the tile and replicates the result. Returns <see langword="false"/> when there was
    /// none in reach or it resisted; a prop that resisted because of the tool is written to <paramref name="tierBlockedProp"/>.
    /// </summary>
    private bool TryStrikeAndQueue(PlayerState state, int wx, int wy, in ItemSlot heldSlot, ref MapProp tierBlockedProp)
    {
        if (!_simulation.Entities.IsAlive(state.Entity) ||
            !_simulation.Entities.HasTransform(state.Entity) ||
            !this.IsWithinHarvestRange(_simulation.Entities.GetTransform(state.Entity).Position, wx, wy))
        {
            return false;
        }

        if (!_chunkWorld.TryGetPropAt(wx, wy, out MapProp existing) ||
            existing.Type == MapPropKind.None ||
            existing.Destructibility.IsDestroyed ||
            !existing.Destructibility.IsDestructible)
        {
            return false;
        }

        PropStrikeOutcome strike = this.Strike(state, wx, wy, in existing, in heldSlot, replicateToolWear: true, out _);
        if (!strike.Damaged)
        {
            if (strike.Evaluation.Outcome != ToolStrikeOutcome.Optimal || strike.Evaluation.EffectiveTier < existing.Destructibility.HarvestTier)
            {
                tierBlockedProp = existing;
            }

            return false;
        }

        this.QueuePropChange(wx, wy, strike.Prop.Destructibility.CurrentDurability, strike.Prop.Destructibility.IsDestroyed, strike.Prop.GrowthStage);
        return true;
    }

    private void QueuePropChange(int tileX, int tileY, float durability, bool isDestroyed, TreeGrowthStage stage)
    {
        (int offset, int count) = _appendTileRecipients(tileX, tileY);
        if (count > 0)
        {
            _outbound.Pending.PropChanges.Add(new OutboundPropChange(offset, count, tileX, tileY, durability, isDestroyed, stage));
        }
    }
}
