// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Inventory;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Props;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Stamina;
using Carbon.Combat.Cooldowns;
using Carbon.Combat.Hitboxes;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Progression;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Application.World.Replication.Messages;

namespace Carbon.Application.World.Actions;

/// <summary>
/// A player's primary action and skills (audit SOLID-1, extracted from <see cref="AuthoritativeWorld"/>): switching to the
/// chosen hotbar slot, eating or drinking a consumable, placing a kit, shooting a ranged weapon (mana, wear, projectile),
/// a melee strike (arc query, explicit target fallback, crits, wear) or a tool swing at the world, and active skills
/// (cost, cooldown, self-restore or arc damage). Also wears tools and armor. Runs inside the world tick lock.
/// </summary>
internal sealed class PlayerActionService
{
    /// <summary>Cooldown slot of the primary attack / tool swing.</summary>
    public const uint AttackAbilityId = 1U;

    /// <summary>Shared action-lock cooldown set by active skills to block skill chaining and basic attacks until cast finishes.</summary>
    public const uint ActionLockAbilityId = 2U;

    /// <summary>Cooldown slot base for skills (<c>SkillAbilityIdBase + skillId</c>).</summary>
    public const uint SkillAbilityIdBase = 100U;

    /// <summary>Cooldown slot of consumables.</summary>
    public const uint ConsumableAbilityId = 5U;

    /// <summary>Minimum melee reach; melee weapons may reach further (up to 96px).</summary>
    public const float MeleeStrikeRangePx = 56f;

    private readonly WorldSimulation _simulation;
    private readonly int _tickRate;
    private readonly uint _monsterLayer;
    private readonly Func<ItemRules> _itemRules;
    private readonly Func<ulong> _currentTick;
    private readonly OutboundTickBuffer _outbound;
    private readonly CombatService _combat;
    private readonly ProjectileService _projectiles;
    private readonly PropHarvestService _props;
    private readonly InventoryService _inventory;
    private readonly NeedsService _needs;
    private readonly StaminaService _stamina;
    private readonly IPlayerActionHost _host;
    private readonly IGameplayEntropy _entropy;
    private readonly Entity[] _hitScratch = new Entity[32];
    private readonly Entity[] _damagedScratch = new Entity[32];

    /// <summary>Initializes a new instance of the <see cref="PlayerActionService"/> class.</summary>
    public PlayerActionService(
        WorldSimulation simulation,
        int tickRate,
        uint monsterLayer,
        Func<ItemRules> itemRules,
        Func<ulong> currentTick,
        OutboundTickBuffer outbound,
        CombatService combat,
        ProjectileService projectiles,
        PropHarvestService props,
        InventoryService inventory,
        NeedsService needs,
        StaminaService stamina,
        IPlayerActionHost host,
        IGameplayEntropy entropy)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _tickRate = tickRate;
        _monsterLayer = monsterLayer;
        _itemRules = itemRules ?? throw new ArgumentNullException(nameof(itemRules));
        _currentTick = currentTick ?? throw new ArgumentNullException(nameof(currentTick));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _combat = combat ?? throw new ArgumentNullException(nameof(combat));
        _projectiles = projectiles ?? throw new ArgumentNullException(nameof(projectiles));
        _props = props ?? throw new ArgumentNullException(nameof(props));
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _needs = needs ?? throw new ArgumentNullException(nameof(needs));
        _stamina = stamina ?? throw new ArgumentNullException(nameof(stamina));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
    }

    private ItemRules Rules => _itemRules();

    private bool RollCritical(PlayerState state, float bonusChance = 0f)
    {
        ulong tick = _currentTick();
        float chance = Math.Clamp(state.Stats.CritChance + bonusChance, 0f, 1f);
        return CombatService.RollCriticalHit(chance, _entropy.KeyAt(tick), tick, state.Session.PlayerNetworkId, ++state.CombatRollNonce);
    }

    private ulong Tick => _currentTick();

    private bool IsCooldownReady(Entity entity, uint abilityId) =>
        !_simulation.Entities.GetAttachmentStore<CooldownTracker>().TryGet(entity, out CooldownTracker? tracker) ||
        tracker.IsReady(abilityId, this.Tick);

    private void StartCooldown(Entity entity, uint abilityId, uint durationTicks) =>
        _simulation.Entities.GetAttachmentStore<CooldownTracker>()
            .GetOrAdd(entity, static () => new CooldownTracker())
            .StartCooldown(abilityId, this.Tick, durationTicks);

    public void Attack(PlayerState state)
    {
        if (!_simulation.Entities.IsAlive(state.Entity) ||
            !_simulation.Entities.HasTransform(state.Entity))
        {
            return;
        }

        if (AbilityInputEncoding.TryDecodeSkill(state.PendingAttackAbility, out ushort skillSlot))
        {
            this.UseSkill(state, skillSlot);
            return;
        }

        if (!this.IsCooldownReady(state.Entity, ActionLockAbilityId))
        {
            return;
        }

        if (state.PendingAttackAbility < 9 && state.PendingAttackAbility != state.Session.SelectedHotbarSlot)
        {
            byte tier = _inventory.ResolveHarvestTier(state.Inventory, state.PendingAttackAbility);
            state.Session = state.Session with { SelectedHotbarSlot = state.PendingAttackAbility, SelectedHarvestTier = tier };
            _host.RecomputeDerivedStats(state);
            _host.BroadcastEquipment(state);
            state.IsStatsDirty = true;
            _host.MarkCharacterDirty(state, inventoryChanged: false);
        }

        ItemSlot activeSlot = state.Session.SelectedHotbarSlot < state.Inventory.Capacity
            ? state.Inventory.GetSlot(state.Session.SelectedHotbarSlot)
            : ItemSlot.Empty;

        if (this.TryUseConsumable(state, in activeSlot))
        {
            return;
        }

        // Attacking, harvesting or building stands a resting player up (eating does not).
        _host.Wake(state);

        if (!this.IsCooldownReady(state.Entity, AttackAbilityId))
        {
            return;
        }

        ItemArchetype? placeable = activeSlot.Quantity > 0 &&
            this.Rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? archetype) &&
            archetype.Category == ItemCategory.Placeable
                ? archetype
                : null;

        Vector2 attackerPos = _simulation.Entities.GetTransform(state.Entity).Position;
        if (placeable is not null)
        {
            this.StartCooldown(state.Entity, AttackAbilityId, this.AttackCooldownTicks(state));
            _host.UsePlaceable(state, attackerPos, activeSlot, placeable);
            return;
        }

        Vector2 rawAim = state.PendingAttackAim - attackerPos;
        Vector2 aimDir = rawAim.LengthSquared() > 1e-4f ? Vector2.Normalize(rawAim) : Vector2.UnitX;

        ItemArchetype? rangedDef = activeSlot.Quantity > 0 &&
            this.Rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? weaponDef) &&
            weaponDef.ProjectileSpeed > 0f
                ? weaponDef
                : null;

        int hitCount = rangedDef is null ? this.FindMeleeTargets(state, in activeSlot, attackerPos, aimDir) : 0;

        // ADR-033 amendment: a melee, tool or bare-hand swing pays only when it reaches a target (a monster, or a prop or
        // structure in reach). A whiff is free but still starts the cooldown. A shot pays on release: the shot is spent.
        // A paid swing the player cannot afford is refused: no cooldown, no damage, no wear.
        bool connects = rangedDef is not null || hitCount > 0 || _props.HasStrikeTarget(state, attackerPos, aimDir);
        if (connects && !_stamina.TrySpend(state, _stamina.GetSwingCost(this.Rules, in activeSlot)))
        {
            return;
        }

        this.StartCooldown(state.Entity, AttackAbilityId, this.AttackCooldownTicks(state));

        if (rangedDef is not null)
        {
            bool isStaff = (rangedDef.Capabilities & ToolCapabilities.MagicFocus) != 0;
            byte focusRank = isStaff ? state.Progression.GetSkillRank(SkillCatalog.ArcaneFocusId) : (byte)0;
            byte bowRank = !isStaff ? state.Progression.GetSkillRank(SkillCatalog.BowMasteryId) : (byte)0;

            float manaCost = rangedDef.AttackManaCost * MathF.Max(0.50f, 1f - (focusRank * 0.06f));
            if (!state.TrySpendMana(manaCost))
            {
                return;
            }

            CombatStrikeEvaluation rangedEval = ToolUsagePolicy.EvaluateCombatStrike(this.Rules, in activeSlot);
            bool rangedCrit = this.RollCritical(state);

            // Staffs (MagicFocus) scale with spell power + Arcane Focus; bows with physical attack + Bow Mastery (ADR-021 D4).
            float rangedScale = isStaff
                ? state.Stats.SpellPowerMultiplier * (1f + (focusRank * 0.14f))
                : state.Stats.AttackMultiplier * (1f + (bowRank * 0.12f));
            float finalRangedDmg = CombatRoll.ApplyCritical(rangedEval.Damage * rangedScale, rangedCrit, state.Stats.CritDamage);
            float projSpeed = rangedDef.ProjectileSpeed * (1f + (bowRank * 0.06f));

            if (this.WearActiveTool(state, in activeSlot, 0.8f, out ItemSlot degradedRanged))
            {
                _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(
                    state.Session.ConnectionId,
                    state.Session.SelectedHotbarSlot,
                    degradedRanged));
            }

            _combat.QueueSkillCast(attackerPos, aimDir, state.Session.PlayerNetworkId, AbilityInputEncoding.EncodePlayerProjectileCast(rangedDef.ProjectileArchetype));

            uint lifeTicks = (uint)Math.Max(12, MathF.Ceiling(rangedDef.AttackRange / projSpeed * _tickRate));
            _ = _projectiles.Spawn(
                state.Session.PlayerNetworkId,
                state.Session.ConnectionId,
                fromPlayer: true,
                attackerPos + (aimDir * 10f),
                aimDir * projSpeed,
                rangedDef.ProjectileArchetype,
                finalRangedDmg,
                rangedCrit,
                lifeTicks);
            return;
        }

        if (hitCount == 0)
        {
            _props.SwingAtWorld(state, attackerPos, aimDir, in activeSlot);
            return;
        }

        CombatStrikeEvaluation combatEval = ToolUsagePolicy.EvaluateCombatStrike(this.Rules, in activeSlot);
        ResolveMeleeMasteryBonuses(state, in activeSlot, this.Rules, out float masteryDmgMult, out float bonusCritChance);
        bool isCrit = combatEval.Outcome == ToolStrikeOutcome.Optimal &&
            (this.RollCritical(state) || (bonusCritChance > 0f && this.RollBonusCritical(state, bonusCritChance)));
        float finalDamage = CombatRoll.ApplyCritical(combatEval.Damage * state.Stats.AttackMultiplier * masteryDmgMult, isCrit, state.Stats.CritDamage);

        bool anyDamaged = _combat.ApplyMonsterHits(state, attackerPos, aimDir, _hitScratch.AsSpan(0, hitCount), finalDamage, isCrit, knockbackSpeed: 135f);

        if (anyDamaged &&
            combatEval.DurabilityLoss > 0f &&
            this.WearActiveTool(state, in activeSlot, combatEval.DurabilityLoss, out ItemSlot degradedCombatSlot))
        {
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(
                state.Session.ConnectionId,
                state.Session.SelectedHotbarSlot,
                degradedCombatSlot));
        }
    }

    private uint AttackCooldownTicks(PlayerState state) =>
        _needs.ScaleAttackCooldown(state.Entity, GetAttackCooldownTicks(_tickRate, state.Stats.AttackSpeedMultiplier));

    /// <summary>Fills <c>_hitScratch</c> with the monsters a melee swing reaches; returns how many.</summary>
    private int FindMeleeTargets(PlayerState state, in ItemSlot activeSlot, Vector2 attackerPos, Vector2 aimDir)
    {
        float meleeRange = MeleeStrikeRangePx;
        if (!activeSlot.IsEmpty && this.Rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? meleeDef) && (meleeDef.Capabilities & ToolCapabilities.MeleeWeapon) != 0)
        {
            meleeRange = Math.Clamp(meleeDef.AttackRange, MeleeStrikeRangePx, 96f);
        }

        HitboxQuery.QueryArc(
            _simulation,
            attackerPos,
            aimDir,
            radius: meleeRange,
            halfAngleRadians: 1.05f,
            _hitScratch,
            out int hitCount,
            layerMask: _monsterLayer,
            ignoreEntity: state.Entity);

        if (hitCount == 0 && state.PendingAttackTargetId != 0UL &&
            _simulation.TryGetEntityByNetworkId(state.PendingAttackTargetId, out Entity explicitTarget) &&
            _simulation.Entities.HasTransform(explicitTarget) &&
            _simulation.Entities.HasCollider(explicitTarget) &&
            (_simulation.Entities.GetCollider(explicitTarget).Layer & _monsterLayer) != 0U &&
            Vector2.DistanceSquared(attackerPos, _simulation.Entities.GetTransform(explicitTarget).Position) <= (meleeRange * meleeRange))
        {
            _hitScratch[0] = explicitTarget;
            hitCount = 1;
        }

        return hitCount;
    }

    /// <summary>
    /// Attack and tool swing cooldown: the base <c>max(10, tickRate / 2)</c> ticks divided by the attack speed multiplier
    /// (capped by <c>progression.json</c>), never below 5 ticks.
    /// </summary>
    /// <param name="tickRate">Simulation tick rate.</param>
    /// <param name="attackSpeedMultiplier">Derived attack speed.</param>
    /// <returns>Cooldown ticks.</returns>
    public static uint GetAttackCooldownTicks(int tickRate, float attackSpeedMultiplier)
    {
        float baseTicks = Math.Max(10, tickRate / 2);
        float speed = attackSpeedMultiplier >= 1f ? attackSpeedMultiplier : 1f;
        return (uint)Math.Max(5, (int)MathF.Round(baseTicks / speed));
    }

    private bool TryUseConsumable(PlayerState state, in ItemSlot activeSlot)
    {
        if (_host.TryBeginEating(state, in activeSlot))
        {
            return true;
        }

        if (activeSlot.IsEmpty || activeSlot.Quantity <= 0 ||
            !this.Rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? def) ||
            def.Category != ItemCategory.Consumable)
        {
            return false;
        }

        if (!this.IsCooldownReady(state.Entity, ConsumableAbilityId))
        {
            return true;
        }

        if (def.UnlocksSkillId > 0)
        {
            _ = this.TryUseSkillScroll(state, def);
            return true;
        }

        if (!this.ApplyConsumableRestores(state, def))
        {
            return false;
        }

        this.StartCooldown(state.Entity, ConsumableAbilityId, (uint)Math.Max(15, (int)MathF.Round(_tickRate * 1.5f)));
        state.IsStatsDirty = true;

        _ = state.Inventory.TryConsumeOne(state.Session.SelectedHotbarSlot, out ItemSlot updatedSlot);
        _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, state.Session.SelectedHotbarSlot, updatedSlot));
        _host.MarkCharacterDirty(state, inventoryChanged: true);
        return true;
    }

    /// <summary>Applies a consumable's HP/MP/stamina restores; returns false when nothing could be restored.</summary>
    public bool ApplyConsumableRestores(PlayerState state, ItemArchetype def, float restoreScale = 1f)
    {
        bool used = false;
        float combatTextAmount = 0f;
        float resultingHealth = 0f;
        float scale = restoreScale > 0f ? restoreScale : 1f;

        if (def.HealHealth > 0f && _simulation.Entities.HasHealth(state.Entity))
        {
            HealthComponent currentHp = _simulation.Entities.GetHealth(state.Entity);
            if (currentHp.Current < currentHp.Max)
            {
                float heal = def.HealHealth * scale;
                HealthComponent healed = HealthMath.Heal(in currentHp, heal);
                _simulation.Entities.SetHealth(state.Entity, in healed);
                _simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
                combatTextAmount = -heal;
                resultingHealth = healed.Current;
                used = true;
            }
        }

        if (state.RestoreMana(def.RestoreMana * scale))
        {
            used = true;
        }

        if (state.RestoreStamina(def.RestoreStamina * scale))
        {
            used = true;
        }

        if (!used)
        {
            return false;
        }

        if (combatTextAmount < 0f && _simulation.Entities.HasTransform(state.Entity))
        {
            _combat.QueueCombatHit(
                _simulation.Entities.GetTransform(state.Entity).Position,
                state.Session.PlayerNetworkId,
                state.Session.PlayerNetworkId,
                combatTextAmount,
                resultingHealth,
                isCritical: false,
                isKilled: false);
        }

        return true;
    }

    private bool TryUseSkillScroll(PlayerState state, ItemArchetype def)
    {
        ushort skillId = def.UnlocksSkillId;
        if (skillId == 0 ||
            state.Progression.IsSkillUnlocked(skillId) ||
            state.Progression.GetSkillRank(skillId) > 0)
        {
            return false;
        }

        if (!SkillCatalog.Skills.TryGet(skillId, out SkillDefinition? skillDef) ||
            !skillDef.IsAllowedForRace(state.SourceCharacter.Look.RaceId) ||
            state.Level < skillDef.MinLevel)
        {
            return false;
        }

        if (!state.Inventory.TryConsumeOne(state.Session.SelectedHotbarSlot, out ItemSlot updatedSlot))
        {
            return false;
        }

        state.Progression.SetSkillRank(skillId, 1);
        if (!skillDef.IsPassive)
        {
            _ = state.Progression.TryAutoAssignSkill(skillId);
        }

        state.IsStatsDirty = true;

        this.StartCooldown(state.Entity, ConsumableAbilityId, (uint)Math.Max(15, (int)MathF.Round(_tickRate * 0.75f)));
        _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, state.Session.SelectedHotbarSlot, updatedSlot));
        _host.MarkCharacterDirty(state, inventoryChanged: true);

        if (_simulation.Entities.HasTransform(state.Entity))
        {
            Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
            _combat.QueueSkillCast(pos, Vector2.UnitX, state.Session.PlayerNetworkId, (byte)skillId, skillRank: 1);
        }

        return true;
    }

    private void UseSkill(PlayerState state, ushort skillId)
    {
        byte rank = state.Progression.GetSkillRank(skillId);
        if (rank == 0 || !IsSkillEquipped(state.Progression, skillId) || !SkillCatalog.Skills.TryGet(skillId, out SkillDefinition? skillDef))
        {
            return;
        }

        uint abilityId = SkillAbilityIdBase + skillId;
        if (!this.IsCooldownReady(state.Entity, ActionLockAbilityId) ||
            !this.IsCooldownReady(state.Entity, abilityId))
        {
            return;
        }

        SkillSpec spec = skillDef.EvaluateRank(rank);
        float manaCost = spec.ComputeManaCost(state.Stats.MaxMana);
        float staminaCost = spec.ComputeStaminaCost(state.Stats.MaxStamina);
        if (state.CurrentMana < manaCost)
        {
            return;
        }

        // ADR-033: a skill's stamina cost goes through the meter, so exhaustion blocks it and the spend delays regen.
        if (!_stamina.TrySpend(state, staminaCost))
        {
            return;
        }

        _ = state.TrySpendMana(manaCost);
        state.IsStatsDirty = true;
        this.StartCooldown(state.Entity, abilityId, (uint)Math.Max(1, MathF.Ceiling(spec.CooldownSeconds * _tickRate)));
        uint castLockTicks = (uint)Math.Max(1, MathF.Ceiling(spec.CastLockSeconds * _tickRate));
        this.StartCooldown(state.Entity, ActionLockAbilityId, castLockTicks);

        Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
        Vector2 rawAim = state.PendingAttackAim - pos;
        Vector2 aimDir = rawAim.LengthSquared() > 1e-4f ? Vector2.Normalize(rawAim) : Vector2.UnitX;

        Vector2 castCenter = pos;
        if (skillDef.EffectKind == SkillEffectKind.GroundNova)
        {
            float aimDist = rawAim.Length();
            float clamped = MathF.Min(aimDist, spec.CastRange > 0f ? spec.CastRange : 200f);
            castCenter = _combat.ComputeGroundCastPoint(pos, aimDir, clamped);
        }
        else if (skillDef.EffectKind == SkillEffectKind.DashStrike)
        {
            float dashDist = spec.CastRange > 0f ? spec.CastRange : 80f;
            Vector2 landing = _combat.ComputeDashLanding(pos, aimDir, dashDist);
            Transform2D curTx = _simulation.Entities.GetTransform(state.Entity);
            _simulation.Entities.SetTransform(state.Entity, curTx with { Position = landing });
            _simulation.MarkDirty(state.Entity, EntityDirtyMask.Transform);
            castCenter = landing;
        }

        _combat.QueueSkillCast(castCenter, aimDir, state.Session.PlayerNetworkId, (byte)skillId, rank);

        if (skillDef.EffectKind is SkillEffectKind.SelfRestore or SkillEffectKind.SelfBuff)
        {
            if (_simulation.Entities.HasHealth(state.Entity))
            {
                HealthComponent hp = _simulation.Entities.GetHealth(state.Entity);
                float healAmt = spec.SelfHealRatio > 0f ? MathF.Max(12f, hp.Max * spec.SelfHealRatio) : 0f;
                if (healAmt > 0f)
                {
                    HealthComponent healed = HealthMath.Heal(in hp, healAmt);
                    _simulation.Entities.SetHealth(state.Entity, in healed);
                    _simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
                    _combat.QueueCombatHit(pos, state.Session.PlayerNetworkId, state.Session.PlayerNetworkId, -healAmt, healed.Current, false, false);
                }

                float staRestore = spec.ComputeStaminaRestore(state.Stats.MaxStamina);
                if (staRestore > 0f)
                {
                    _ = state.RestoreStamina(staRestore);
                }
            }

            _host.ApplySkillSelfStatus(state, skillDef, in spec);
            _host.MarkCharacterDirty(state, inventoryChanged: false);
            return;
        }

        ItemSlot activeSlot = state.Session.SelectedHotbarSlot < state.Inventory.Capacity
            ? state.Inventory.GetSlot(state.Session.SelectedHotbarSlot)
            : ItemSlot.Empty;
        float weaponBase = ToolUsagePolicy.EvaluateCombatStrike(this.Rules, in activeSlot).Damage;
        float basePower = skillDef.ScalingMode == SkillScalingMode.ArcaneSpell
            ? MathF.Max(weaponBase, 20f + (state.Stats.MaxMana * 0.22f)) * state.Stats.SpellPowerMultiplier
            : weaponBase * state.Stats.AttackMultiplier;
        float skillDamage = basePower * spec.DamageMultiplier;
        float skillBonusCrit = spec.VisualTier >= 3 ? 0.20f : (spec.VisualTier == 2 ? 0.10f : 0f);

        if (skillDef.EffectKind == SkillEffectKind.ProjectileVolley)
        {
            int count = Math.Clamp((int)spec.ProjectileCount, 1, 9);
            float spreadTotal = skillDef.HalfAngleRad * 2f;
            float baseAngle = MathF.Atan2(aimDir.Y, aimDir.X);
            float speed = skillDef.ProjectileSpeed > 0f ? skillDef.ProjectileSpeed : 390f;
            float range = spec.CastRange > 0f ? spec.CastRange : 240f;
            uint lifeTicks = (uint)Math.Max(12, MathF.Ceiling(range / speed * _tickRate));
            ushort visual = skillDef.ProjectileVisual > 0 ? skillDef.ProjectileVisual : (ushort)3;

            float volleyProcChance = skillDef.ProcChance > 0f ? Math.Clamp(skillDef.ProcChance + ((spec.VisualTier - 1) * 0.15f), 0f, 1f) : 0f;
            for (int p = 0; p < count; p++)
            {
                float t = count == 1 ? 0f : ((p / (float)(count - 1)) - 0.5f);
                float angle = baseAngle + (t * spreadTotal);
                Vector2 dir = new(MathF.Cos(angle), MathF.Sin(angle));
                bool projCrit = this.RollCritical(state, skillBonusCrit);
                float projDamage = CombatRoll.ApplyCritical(skillDamage, projCrit, state.Stats.CritDamage);
                _ = _projectiles.Spawn(
                    state.Session.PlayerNetworkId,
                    state.Session.ConnectionId,
                    fromPlayer: true,
                    pos + (dir * 10f),
                    dir * speed,
                    visual,
                    projDamage,
                    isCritical: projCrit,
                    lifeTicks,
                    skillDef.ProcEffectKey,
                    volleyProcChance,
                    spec.ProcLevel);
            }

            _host.MarkCharacterDirty(state, inventoryChanged: false);
            return;
        }

        float hitAngle = skillDef.EffectKind is SkillEffectKind.GroundNova or SkillEffectKind.DashStrike
            ? MathF.PI
            : spec.HalfAngleRad;
        HitboxQuery.QueryArc(_simulation, castCenter, aimDir, spec.Radius, hitAngle, _hitScratch, out int hitCount, _monsterLayer, state.Entity);
        if (hitCount > 0)
        {
            ReadOnlySpan<Entity> hits = _hitScratch.AsSpan(0, hitCount);
            bool hitCrit = this.RollCritical(state, skillBonusCrit);
            float hitDamage = CombatRoll.ApplyCritical(skillDamage, hitCrit, state.Stats.CritDamage);
            _ = _combat.ApplyMonsterHits(state, castCenter, aimDir, hits, hitDamage, isCritical: hitCrit, knockbackSpeed: skillDef.KnockbackSpeed, _damagedScratch, out int damagedCount);
            if (damagedCount > 0)
            {
                _host.ApplySkillProcToMonsters(state, skillDef, in spec, _damagedScratch.AsSpan(0, damagedCount));
            }
        }

        _host.MarkCharacterDirty(state, inventoryChanged: false);
    }

    /// <summary>
    /// Wears the held item by <paramref name="loss"/> (ADR-035). The step that takes it to 0 destroys it: the slot is
    /// emptied, stats are recomputed, the new look is broadcast and the owner gets a <see cref="DurabilityAlertKind.Broke"/>
    /// alert; reaching the critical share queues a one-time <see cref="DurabilityAlertKind.AboutToBreak"/>. The caller
    /// pushes <paramref name="updatedSlot"/> (<see cref="ItemSlot.Empty"/> after a break) to the owner.
    /// </summary>
    /// <returns><see langword="true"/> when the item changed.</returns>
    public bool WearActiveTool(
        PlayerState state,
        in ItemSlot activeSlot,
        float loss,
        out ItemSlot updatedSlot)
    {
        DurabilityWearOutcome wear = DurabilityWear.Apply(this.Rules, in activeSlot, loss);
        updatedSlot = wear.Slot;
        if (!wear.Changed)
        {
            return false;
        }

        ushort slotIndex = state.Session.SelectedHotbarSlot;
        state.Inventory.SetSlot(slotIndex, in updatedSlot);
        this.QueueWearAlert(state, in activeSlot, in wear);
        if (wear.Broke)
        {
            // The held weapon feeds the derived stats and the look other players see.
            _host.RecomputeDerivedStats(state);
            _host.BroadcastEquipment(state);
            state.IsStatsDirty = true;
        }

        _host.MarkCharacterDirty(state, inventoryChanged: true);
        return true;
    }

    /// <summary>
    /// Wears every equipped armor piece (slots <c>36..39</c>) by <paramref name="loss"/> and pushes each change to the
    /// owner. A piece taken to 0 is destroyed (ADR-035): its slot empties, the owner gets a break alert, and stats are
    /// recomputed and the new look broadcast once.
    /// </summary>
    public void WearArmor(PlayerState victim, float loss)
    {
        bool anyBroke = false;
        bool anyChanged = false;
        ItemRules rules = this.Rules;
        for (int sIdx = PlayerInventoryLayout.HeadSlot; sIdx <= PlayerInventoryLayout.FeetSlot; sIdx++)
        {
            if (sIdx >= victim.Inventory.Capacity)
            {
                break;
            }

            ItemSlot slot = victim.Inventory.GetSlot(sIdx);
            DurabilityWearOutcome wear = DurabilityWear.Apply(rules, in slot, loss);
            if (!wear.Changed)
            {
                continue;
            }

            anyChanged = true;
            ItemSlot updated = wear.Slot;
            victim.Inventory.SetSlot(sIdx, in updated);
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(victim.Session.ConnectionId, (ushort)sIdx, updated));
            this.QueueWearAlert(victim, in slot, in wear);
            anyBroke |= wear.Broke;
        }

        if (anyBroke)
        {
            _host.RecomputeDerivedStats(victim);
            _host.BroadcastEquipment(victim);
            victim.IsStatsDirty = true;
        }

        if (anyChanged)
        {
            _host.MarkCharacterDirty(victim, inventoryChanged: true);
        }
    }

    private void QueueWearAlert(PlayerState owner, in ItemSlot before, in DurabilityWearOutcome wear)
    {
        DurabilityAlertKind kind = wear.Broke
            ? DurabilityAlertKind.Broke
            : wear.ReachedCritical ? DurabilityAlertKind.AboutToBreak : DurabilityAlertKind.None;
        if (kind == DurabilityAlertKind.None)
        {
            return;
        }

        _outbound.Pending.DurabilityAlerts.Add(new OutboundDurabilityAlert(
            owner.Session.ConnectionId,
            kind,
            before.ItemId,
            ItemEnhancementPolicy.GetUpgradeLevel(in before)));
    }

    private static void ResolveMeleeMasteryBonuses(
        PlayerState state,
        in ItemSlot activeSlot,
        ItemRules rules,
        out float damageMultiplier,
        out float bonusCritChance)
    {
        damageMultiplier = 1f;
        bonusCritChance = 0f;

        if (!activeSlot.IsEmpty && rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? def) && def is not null)
        {
            if ((def.Capabilities & ToolCapabilities.MeleeWeapon) != 0)
            {
                byte bladeRank = state.Progression.GetSkillRank(SkillCatalog.BladeMasteryId);
                damageMultiplier += bladeRank * 0.12f;
                bonusCritChance += bladeRank * 0.025f;
                return;
            }

            if ((def.Capabilities & ToolCapabilities.ChopFlora) != 0)
            {
                byte axeRank = state.Progression.GetSkillRank(SkillCatalog.AxeMasteryId);
                damageMultiplier += axeRank * 0.10f;
                return;
            }

            if ((def.Capabilities & ToolCapabilities.MineMineral) != 0)
            {
                byte pickRank = state.Progression.GetSkillRank(SkillCatalog.PickaxeMasteryId);
                damageMultiplier += pickRank * 0.10f;
                return;
            }

            if (def.Category is ItemCategory.Weapon or ItemCategory.Tool)
            {
                return;
            }
        }

        byte unarmedRank = state.Progression.GetSkillRank(SkillCatalog.UnarmedMasteryId);
        damageMultiplier += unarmedRank * 0.18f;
        bonusCritChance += unarmedRank * 0.025f;
    }

    private bool RollBonusCritical(PlayerState state, float chance) =>
        _entropy.KeyAt(_currentTick()).CreateRandom(GameplayDomain.StatusProc, _currentTick() + 13UL, state.Session.PlayerNetworkId).NextBool(chance);

    private static bool IsSkillEquipped(CharacterProgressionState progression, ushort skillId)
    {
        for (int i = 0; i < CharacterProgressionState.MaxEquippedSkillSlots; i++)
        {
            if (progression.GetEquippedSkill(i) == skillId)
            {
                return true;
            }
        }

        return false;
    }
}
