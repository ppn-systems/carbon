// Copyright (c) 2026 PPN Systems. All rights reserved.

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
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Application.World.Replication.Messages;
using Carbon.Items.Catalog.Tools;
using Carbon.Maps.Props.Growth;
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
    /// <summary>Item code of the sapling a felled tree or a dug-up stump may drop (ADR-040 D1).</summary>
    public const string SaplingCode = "sapling";

    /// <summary>Item code of the rare find a Gatherer's Luck line rolls (ADR-052).</summary>
    public const string ArcaneDustCode = "arcane_dust";

    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly float _tileSize;
    private readonly Func<MapPropKind, int, int, ulong> _regrowDelayTicks;
    private readonly Func<TreeGrowthRules> _treeRules;
    private readonly Func<PropHarvestTable> _harvest;
    private readonly int _tickRate;
    private readonly GameplayEntropy _entropy;
    private readonly Func<ItemRules> _itemRules;
    private readonly Func<ulong> _currentTick;
    private readonly GroundLootService _groundLoot;
    private readonly ConstructionService _construction;
    private readonly OutboundTickBuffer _outbound;
    private readonly HashSet<long> _dirtyChunks;
    private readonly Func<int, int, (int Offset, int Count)> _appendTileRecipients;
    private readonly Func<Entity, int, int, bool> _isInSight;
    private readonly ToolWearHandler _wearTool;
    private readonly Action<PlayerState, uint> _grantHarvestExperience;

    /// <summary>Gets or sets who hears a prop broken by a player outside Creative Mode (ADR-108).</summary>
    public Action<PlayerState>? Harvested { get; set; }

    /// <summary>Gets or sets the harvest yield multiplier of a harvester (ADR-126 D11).</summary>
    public Func<PlayerState, float> YieldMultiplier { get; set; } = static _ => 1f;

    /// <summary>Initializes a new instance of the <see cref="PropHarvestService"/> class.</summary>
    public PropHarvestService(
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        float tileSize,
        Func<MapPropKind, int, int, ulong> regrowDelayTicks,
        Func<TreeGrowthRules> treeRules,
        Func<PropHarvestTable> harvest,
        int tickRate,
        GameplayEntropy entropy,
        Func<ItemRules> itemRules,
        Func<ulong> currentTick,
        GroundLootService groundLoot,
        ConstructionService construction,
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
        _harvest = harvest ?? throw new ArgumentNullException(nameof(harvest));
        _tickRate = tickRate;
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
        _itemRules = itemRules ?? throw new ArgumentNullException(nameof(itemRules));
        _currentTick = currentTick ?? throw new ArgumentNullException(nameof(currentTick));
        _groundLoot = groundLoot ?? throw new ArgumentNullException(nameof(groundLoot));
        _construction = construction ?? throw new ArgumentNullException(nameof(construction));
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
            if (!_chunkWorld.TryDamagePropAt(tileX, tileY, 999999f, byte.MaxValue, respawnAtTick: 0UL, out MapProp creativeUpdated))
            {
                return new PropStrikeOutcome(false, existing, this.ChunkRevision(tileX, tileY), new PropStrikeEvaluation(999999f, byte.MaxValue, 0f, ToolStrikeOutcome.Optimal));
            }

            if (isTree && existing.GrowthStage == TreeGrowthStage.Mature && creativeUpdated.Destructibility.IsDestroyed)
            {
                if (_chunkWorld.TrySetTreeStageAt(tileX, tileY, TreeGrowthStage.Stump, creativeUpdated.Destructibility, nextStageTick: 0UL, out MapProp clearedTree))
                {
                    creativeUpdated = clearedTree;
                }
            }

            _ = _dirtyChunks.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY)));
            return new PropStrikeOutcome(
                true,
                creativeUpdated,
                this.ChunkRevision(tileX, tileY),
                new PropStrikeEvaluation(999999f, byte.MaxValue, 0f, ToolStrikeOutcome.Optimal));
        }

        ItemRules rules = _itemRules();

        TreeGrowthRules trees = _treeRules();
        ToolTargetKind targetKind = ToToolTargetKind(existing.Category);
        PropStrikeEvaluation eval = isTree && existing.GrowthStage == TreeGrowthStage.Stump
            ? ToolUsagePolicy.EvaluateStumpDig(rules, in heldSlot, trees.DigBareHandDamage, trees.DigAxeEfficiency)
            : ToolUsagePolicy.EvaluatePropStrike(
                rules,
                in heldSlot,
                targetKind,
                existing.Destructibility.HarvestTier);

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
        ulong respawnAt = regrowDelay > 0UL ? _currentTick() + regrowDelay : 0UL;
        if (!_chunkWorld.TryDamagePropAt(tileX, tileY, harvestDmg, eval.EffectiveTier, respawnAt, out MapProp updated))
        {
            return new PropStrikeOutcome(false, existing, this.ChunkRevision(tileX, tileY), eval);
        }

        _ = _dirtyChunks.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY)));
        uint revision = this.ChunkRevision(tileX, tileY);
        if (updated.Destructibility.IsDestroyed)
        {
            this.Harvested?.Invoke(state);
        }

        if (updated.Destructibility.IsDestroyed && isTree)
        {
            updated = this.FellOrDigUp(state, tileX, tileY, in existing, in updated, rules, trees);
            revision = this.ChunkRevision(tileX, tileY);
        }
        else if (updated.Destructibility.IsDestroyed)
        {
            PropHarvestTable harvest = _harvest();
            ItemSlot drop = PropHarvestDropResolver.ResolveDrop(rules, harvest, updated.Type, out uint propXp);
            if (!drop.IsEmpty)
            {
                drop = drop with { Quantity = this.BlessedQuantity(state, drop.Quantity, tileX, tileY) };
                Vector2 propDropPos = new((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
                _groundLoot.Spawn(propDropPos, in drop, fromProp: true);
                this.RollEnchantYield(state, rules, propDropPos, drop.ItemId, tileX, tileY);
                ulong tick = _currentTick();
                DeterministicRandom bonusRandom = _entropy.KeyAt(tick).CreateRandom(GameplayDomain.VeinBonus, tick, ((ulong)(uint)tileX << 32) | (uint)tileY);
                ItemSlot bonus = PropHarvestDropResolver.ResolveBonusDrop(rules, harvest, updated.Type, bonusRandom.NextFloat());
                if (!bonus.IsEmpty)
                {
                    _groundLoot.Spawn(propDropPos + new Vector2(6f, 4f), in bonus, fromProp: true);
                }
            }

            _grantHarvestExperience(state, propXp > 0U ? propXp : 15U);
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
        int aimTx = (int)MathF.Floor(state.PendingAttackAim.X / _tileSize);
        int aimTy = (int)MathF.Floor(state.PendingAttackAim.Y / _tileSize);
        if (this.IsStrikeableProp(attackerPos, aimTx, aimTy))
        {
            return true;
        }

        Vector2 sideDir = new(-aimDir.Y, aimDir.X);
        ReadOnlySpan<Vector2> probes =
        [
            attackerPos + (aimDir * 24f),
            attackerPos + (((aimDir * 0.85f) + (sideDir * 0.52f)) * 24f),
            attackerPos + (((aimDir * 0.85f) - (sideDir * 0.52f)) * 24f),
        ];

        for (int i = 0; i < probes.Length; i++)
        {
            if (this.IsStrikeableProp(attackerPos, (int)MathF.Floor(probes[i].X / _tileSize), (int)MathF.Floor(probes[i].Y / _tileSize)))
            {
                return true;
            }
        }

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
        int aimTx = (int)MathF.Floor(state.PendingAttackAim.X / _tileSize);
        int aimTy = (int)MathF.Floor(state.PendingAttackAim.Y / _tileSize);

        int blockedTx = 0;
        int blockedTy = 0;
        MapProp blockedProp = default;
        bool hasBlocked = false;

        if (this.IsWithinHarvestRange(attackerPos, aimTx, aimTy))
        {
            if (this.TryStrikeAndQueue(state, aimTx, aimTy, in heldSlot, ref blockedProp))
            {
                return;
            }

            if (blockedProp.Type != MapPropKind.None)
            {
                blockedTx = aimTx;
                blockedTy = aimTy;
                hasBlocked = true;
            }
        }

        if (!hasBlocked)
        {
            Vector2 sideDir = new(-aimDir.Y, aimDir.X);
            ReadOnlySpan<Vector2> probes =
            [
                attackerPos + (aimDir * 24f),
                attackerPos + (((aimDir * 0.85f) + (sideDir * 0.52f)) * 24f),
                attackerPos + (((aimDir * 0.85f) - (sideDir * 0.52f)) * 24f),
            ];

            for (int i = 0; i < probes.Length; i++)
            {
                int wx = (int)MathF.Floor(probes[i].X / _tileSize);
                int wy = (int)MathF.Floor(probes[i].Y / _tileSize);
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
                    break;
                }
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
            this.StrikeStructure(state, aimTx, aimTy, in targetStruct, in heldSlot);
        }
    }

    private void StrikeStructure(PlayerState state, int tileX, int tileY, in StructureTile target, in ItemSlot heldSlot)
    {
        if (!_construction.TryCreateActor(state.Entity, state.SourceCharacter.Id, state.Inventory.Slots, out BuildActor actor, state.IsCreative))
        {
            return;
        }

        if (_construction.JudgeStructure(actor, tileX, tileY) != BuildOutcomeCode.Ok)
        {
            this.QueueUnchanged(state.Session.ConnectionId, tileX, tileY, in target);
            return;
        }

        if (state.IsCreative)
        {
            _ = _construction.DamageStructure(actor, tileX, tileY, 999999f, dropRefund: false);
            return;
        }

        float damage = SkillMasteryPolicy.EvaluateStructureDamage(
            _itemRules(),
            in heldSlot,
            state.Progression,
            target.Material == StructureMaterial.Wood,
            out byte toolTier);

        if (toolTier >= target.Destructibility.HarvestTier)
        {
            _ = _construction.DamageStructure(actor, tileX, tileY, damage);
        }
    }

    // A refused blow answers as a prop that resists does, to the striker alone: the piece's state is as it was.
    private void QueueUnchanged(ulong connectionId, int tileX, int tileY, in StructureTile tile)
    {
        int offset = _outbound.Pending.Recipients.Count;
        _outbound.Pending.Recipients.Add(connectionId);
        _outbound.Pending.StructureChanges.Add(new OutboundStructureChange(offset, 1, tileX, tileY, (byte)tile.Type, (byte)tile.DoorState));
    }

    /// <summary>
    /// A tree just broke (ADR-040 D1, amended). Only a felled mature tree leaves a stump that grows back. A stump dug up, a
    /// young tree felled or a sapling cut clears the tile for good: destroyed at its stage, with no timer, so nothing
    /// regrows and the tile can be built on or planted. Drops the stage's wood, a cut sapling comes back as its item, and
    /// a mature tree or a stump may drop a sapling and a felled mature tree its harvest bonus (rolled on GameplayEntropy).
    /// Grants experience.
    /// </summary>
    private MapProp FellOrDigUp(PlayerState state, int tileX, int tileY, in MapProp existing, in MapProp broken, ItemRules rules, TreeGrowthRules trees)
    {
        ulong tick = _currentTick();
        TreeGrowthStage stage = existing.GrowthStage;
        bool leavesStump = stage == TreeGrowthStage.Mature;
        PropDestructibility next = leavesStump ? trees.StateOf(existing.Type, TreeGrowthStage.Stump) : broken.Destructibility;
        ulong growsAt = leavesStump ? tick + trees.StageTicks(TreeGrowthStage.Stump, _tickRate) : 0UL;
        if (!_chunkWorld.TrySetTreeStageAt(tileX, tileY, leavesStump ? TreeGrowthStage.Stump : stage, next, growsAt, out MapProp after))
        {
            after = broken;
        }

        DeterministicRandom random = _entropy.KeyAt(tick).CreateRandom(GameplayDomain.SaplingDrop, tick, ((ulong)(uint)tileX << 32) | (uint)tileY);
        int saplings = stage switch
        {
            TreeGrowthStage.Mature => random.NextBool(trees.MatureSaplingChance) ? 1 : 0,
            TreeGrowthStage.Stump => random.NextBool(trees.StumpSaplingChance) ? 1 : 0,
            TreeGrowthStage.Sapling => 1, // uprooted: the sapling comes back, so a misplaced one can be moved
            TreeGrowthStage.Young => 0,
            _ => 0,
        };
        Vector2 dropPos = new((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
        PropHarvestTable harvest = _harvest();
        _ = harvest.TryGet(existing.Type, out PropHarvestRule rule);
        this.SpawnDrop(rules, dropPos, rule.ItemCode, this.BlessedQuantity(state, trees.YieldOf(stage), tileX, tileY));
        this.SpawnDrop(rules, dropPos + new Vector2(6f, 4f), SaplingCode, saplings);
        if (trees.YieldOf(stage) > 0 && rule.ItemCode is not null && rules.ItemCatalog.TryGetByCode(rule.ItemCode, out ItemCatalogEntry? wood))
        {
            this.RollEnchantYield(state, rules, dropPos, wood.Id, tileX, tileY);
        }

        if (stage == TreeGrowthStage.Mature)
        {
            // A felled mature tree also rolls its harvest bonus (a palm's coconuts); drawn after the sapling roll.
            ItemSlot bonus = PropHarvestDropResolver.ResolveBonusDrop(rules, harvest, existing.Type, random.NextFloat());
            if (!bonus.IsEmpty)
            {
                _groundLoot.Spawn(dropPos + new Vector2(-6f, 4f), in bonus, fromProp: true);
            }
        }

        _ = PropHarvestDropResolver.ResolveDrop(rules, harvest, existing.Type, out uint propXp);
        uint xp = stage == TreeGrowthStage.Mature ? (propXp > 0U ? propXp : 15U) : 3U;
        _grantHarvestExperience(state, xp);
        return after;
    }

    /// <summary>
    /// Rolls the harvester's yield lines (ADR-052) for a destroyed prop: Rich Yield drops one more
    /// <paramref name="bonusItemId"/>, Gatherer's Luck drops one Arcane Dust. Rolled on the secret key (ADR-026).
    /// </summary>
    private void RollEnchantYield(PlayerState state, ItemRules rules, Vector2 position, uint bonusItemId, int tileX, int tileY)
    {
        float bonus = state.Enchants.Fraction(EnchantEffect.BonusYieldChancePercent);
        float rare = state.Enchants.Fraction(EnchantEffect.RareFindChancePercent);
        if (bonus <= 0f && rare <= 0f)
        {
            return;
        }

        ulong tick = _currentTick();
        DeterministicRandom random = _entropy.KeyAt(tick).CreateRandom(
            GameplayDomain.EnchantYield, tick, state.Session.PlayerNetworkId, ((ulong)(uint)tileX << 32) | (uint)tileY);
        if (bonusItemId != 0U && random.NextFloat() < bonus)
        {
            ItemSlot extra = new(bonusItemId, 1);
            _groundLoot.Spawn(position + new Vector2(-6f, 4f), in extra, fromProp: true);
        }

        if (random.NextFloat() < rare)
        {
            this.SpawnDrop(rules, position + new Vector2(0f, -6f), ArcaneDustCode, 1);
        }
    }

    // A blessed harvest is worth more by a share: the whole part always, the rest by a secret roll.
    private int BlessedQuantity(PlayerState state, int quantity, int tileX, int tileY)
    {
        float multiplier = this.YieldMultiplier(state);
        if (multiplier <= 1f || quantity <= 0)
        {
            return quantity;
        }

        float extra = quantity * (multiplier - 1f);
        int whole = (int)extra;
        ulong tick = _currentTick();
        DeterministicRandom random = _entropy.KeyAt(tick).CreateRandom(
            GameplayDomain.ShrineYield, tick, state.Session.PlayerNetworkId, ((ulong)(uint)tileX << 32) | (uint)tileY);
        return quantity + whole + (random.NextFloat() < extra - whole ? 1 : 0);
    }

    private void SpawnDrop(ItemRules rules, Vector2 position, string? code, int quantity)
    {
        if (quantity > 0 && code is not null && rules.ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? item))
        {
            ItemSlot drop = new(item.Id, quantity);
            _groundLoot.Spawn(position, in drop, fromProp: true);
        }
    }

    private bool IsStrikeableProp(Vector2 attackerPos, int tileX, int tileY) =>
        this.IsWithinHarvestRange(attackerPos, tileX, tileY) &&
        _chunkWorld.TryGetPropAt(tileX, tileY, out MapProp prop) &&
        prop.Type != MapPropKind.None &&
        !prop.Destructibility.IsDestroyed &&
        prop.Destructibility.IsDestructible;

    private static ToolTargetKind ToToolTargetKind(PropCategory category) =>
        category == PropCategory.Mineral
            ? ToolTargetKind.Mineral
            : ToolTargetKind.Flora;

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
