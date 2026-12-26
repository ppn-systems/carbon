// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.Acts;
using System;
using System.Numerics;
using Carbon.Application.World.Bouts;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Inventory;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Props;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Stamina;
using Carbon.Combat.Attacks;
using Carbon.Combat.Hitboxes;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Entities;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Items.Catalog.Tools;
using Carbon.Progression.Skills;

namespace Carbon.Application.World.Actions;

/// <summary>
/// A player's primary action and skills: switching to the chosen hotbar slot, placing a kit, shooting a ranged weapon
/// (mana, wear, projectile), a melee strike (arc query, explicit target fallback, crits, wear) or a tool swing at the
/// world, and active skills (cost, cooldown, self-restore or arc damage). The item in the hand that is eaten or used up
/// goes to <see cref="ConsumableUseService"/>. Runs inside the world tick lock.
/// </summary>
internal sealed class PlayerActionService
{
    /// <summary>Minimum melee reach; melee weapons may reach further (up to 96px).</summary>
    public const float MeleeStrikeRangePx = 56f;

    private readonly WorldSimulation _simulation;
    private readonly int _tickRate;
    private readonly uint _monsterLayer;
    private readonly uint _playerLayer;
    private readonly WorldTables _tables;
    private readonly BagReplicator _replicator;
    private readonly CombatService _combat;
    private readonly ProjectileService _projectiles;
    private readonly PropSwingTarget _swingTarget;
    private readonly PropSwing _swing;
    private readonly InventoryService _inventory;
    private readonly NeedsService _needs;
    private readonly StaminaService _stamina;
    private readonly IPlayerActionContext _host;
    private readonly ConsumableUseService _consumables;
    private readonly HeldItemUse _held;
    private readonly CriticalRolls _criticals;
    private readonly AbilityCooldowns _cooldowns;
    private readonly EquipmentWearService _wear;
    private readonly IWornGear _gear;
    private readonly PlayerActs _acts;
    private readonly Entity[] _hitScratch = new Entity[32];
    private readonly Entity[] _damagedScratch = new Entity[32];

    /// <summary>Initializes a new instance of the <see cref="PlayerActionService"/> class.</summary>
    public PlayerActionService(
        WorldSimulation simulation,
        int tickRate,
        uint monsterLayer,
        uint playerLayer,
        WorldTables tables,
        BagReplicator replicator,
        CombatService combat,
        ProjectileService projectiles,
        PropSwingTarget swingTarget,
        PropSwing swing,
        InventoryService inventory,
        NeedsService needs,
        StaminaService stamina,
        ConsumableUseService consumables,
        HeldItemUse held,
        CriticalRolls criticals,
        AbilityCooldowns cooldowns,
        IPlayerActionContext host,
        EquipmentWearService wear,
        IWornGear gear,
        PlayerActs acts)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _tickRate = tickRate;
        _monsterLayer = monsterLayer;
        _playerLayer = playerLayer;
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _replicator = replicator;
        _combat = combat ?? throw new ArgumentNullException(nameof(combat));
        _projectiles = projectiles ?? throw new ArgumentNullException(nameof(projectiles));
        _swingTarget = swingTarget ?? throw new ArgumentNullException(nameof(swingTarget));
        _swing = swing ?? throw new ArgumentNullException(nameof(swing));
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _needs = needs ?? throw new ArgumentNullException(nameof(needs));
        _stamina = stamina ?? throw new ArgumentNullException(nameof(stamina));
        _consumables = consumables ?? throw new ArgumentNullException(nameof(consumables));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _held = held ?? throw new ArgumentNullException(nameof(held));
        _criticals = criticals ?? throw new ArgumentNullException(nameof(criticals));
        _cooldowns = cooldowns ?? throw new ArgumentNullException(nameof(cooldowns));
        _wear = wear ?? throw new ArgumentNullException(nameof(wear));
        _gear = gear ?? throw new ArgumentNullException(nameof(gear));
        _acts = acts ?? throw new ArgumentNullException(nameof(acts));
    }

    private ItemRules Rules => _tables.ItemRules;

    /// <summary>
    /// Carries out the pending attack input. Returns <see langword="true"/> when it has to stay pending: it came within
    /// <see cref="AttackInputBuffer.Seconds"/> of the end of the swing cooldown and lands when that ends.
    /// </summary>
    public bool Attack(PlayerState state)
    {
        if (!_simulation.Entities.IsAlive(state.Entity) ||
            !_simulation.Entities.HasTransform(state.Entity))
        {
            return false;
        }

        // A held input does nothing while it waits, and is dropped when the player changed what they hold.
        if (state.HeldAttackSlot >= 0)
        {
            if (state.HeldAttackSlot != state.Session.SelectedHotbarSlot)
            {
                return false;
            }

            if (!_cooldowns.IsReady(state.Entity, AbilityIds.Attack))
            {
                return true;
            }
        }

        if (AbilityInputEncoding.TryDecodeSkill(state.PendingAttackAbility, out ushort skillSlot))
        {
            if (!_host.IsAboard(state) && !_host.IsRiding(state))
            {
                this.UseSkill(state, skillSlot);
            }

            return false;
        }

        // ADR-084: nothing acts before the countdown ends.
        if (state.Bout is { IsFighting: false })
        {
            return false;
        }

        if (!_cooldowns.IsReady(state.Entity, AbilityIds.ActionLock))
        {
            return false;
        }

        if (state.PendingAttackAbility < 9 && state.PendingAttackAbility != state.Session.SelectedHotbarSlot)
        {
            byte tier = _inventory.ResolveHarvestTier(state.Inventory, state.PendingAttackAbility);
            state.Session = state.Session with { SelectedHotbarSlot = state.PendingAttackAbility, SelectedHarvestTier = tier };
            _gear.RecomputeDerivedStats(state);
            _gear.BroadcastEquipment(state);
            state.IsStatsDirty = true;
            _host.MarkDirty(state, inventoryChanged: false);
        }

        ItemSlot activeSlot = state.Session.SelectedHotbarSlot < state.Inventory.Capacity
            ? state.Inventory.GetSlot(state.Session.SelectedHotbarSlot)
            : ItemSlot.Empty;

        // Checked after the slot switch above: attacking with another item leaves the boat or mount first.
        if (_host.IsAboard(state) || _host.IsRiding(state))
        {
            return false;
        }

        // ADR-084 D7: no consumables in a duel; one in hand does nothing.
        if (state.Bout is not null && (_needs.TryGetFoodCode(activeSlot.ItemId, out _) ||
            (this.Rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? held) && held.Category is ItemCategory.Consumable or ItemCategory.Placeable)))
        {
            return false;
        }

        // A town lets nothing through but a firework (ADR-109 D5), whatever the slot holds by now.
        if (state.PendingAttackFireworkOnly &&
            !(this.Rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? lit) && lit.Firework > 0))
        {
            return false;
        }

        if (_consumables.TryUse(state, in activeSlot))
        {
            return false;
        }

        // Attacking, harvesting or building stands a resting player up (eating does not), and gives up protection (ADR-124 D3).
        _host.Wake(state);
        _host.EndProtection(state);

        if (!_cooldowns.IsReady(state.Entity, AbilityIds.Attack))
        {
            return this.TryHoldAttack(state);
        }

        ItemArchetype? placeable = activeSlot.Quantity > 0 &&
            this.Rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? archetype) &&
            archetype.Category == ItemCategory.Placeable
                ? archetype
                : null;

        Vector2 attackerPos = _simulation.Entities.GetTransform(state.Entity).Position;
        if (placeable is not null)
        {
            _cooldowns.Start(state.Entity, AbilityIds.Attack, this.TakeAttackCooldownTicks(state));
            if (_host.UsePlaceable(state, attackerPos, activeSlot, placeable))
            {
                _held.Show(state, in activeSlot, isMeal: false);
            }

            return false;
        }

        Vector2 rawAim = state.PendingAttackAim - attackerPos;
        Vector2 aimDir = rawAim.LengthSquared() > 1e-4f ? Vector2.Normalize(rawAim) : Vector2.UnitX;

        ItemArchetype? rangedDef = activeSlot.Quantity > 0 &&
            this.Rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? weaponDef) &&
            weaponDef.ProjectileSpeed > 0f
                ? weaponDef
                : null;

        float meleeReach = 0f;
        int hitCount = rangedDef is null ? this.FindMeleeTargets(state, in activeSlot, attackerPos, aimDir, out meleeReach) : 0;

        // ADR-033 amendment: a melee, tool or bare-hand swing pays only when it reaches a target (a monster, or a prop or
        // structure in reach). A whiff is free but still starts the cooldown. A shot pays on release: the shot is spent.
        // A paid swing the player cannot afford is refused: no cooldown, no damage, no wear.
        bool connects = rangedDef is not null || hitCount > 0 || (state.Bout is null && _swingTarget.HasStrikeTarget(state, attackerPos, aimDir));
        // A shot needs mana and stamina: both are checked before either is paid, so a refused shot costs nothing.
        RangedMasteryBonus rangedMastery = default;
        float manaCost = 0f;
        if (rangedDef is not null)
        {
            rangedMastery = SkillMasteryPolicy.EvaluateRanged(rangedDef, _tables.Skills, state.Progression);
            manaCost = rangedMastery.ShotManaCost(rangedDef.AttackManaCost);
            if (!state.HasMana(manaCost))
            {
                return false;
            }
        }

        if (connects && !_stamina.TrySpend(state, _stamina.GetSwingCost(state, this.Rules, in activeSlot)))
        {
            return false;
        }

        _ = state.TrySpendMana(manaCost);
        _cooldowns.Start(state.Entity, AbilityIds.Attack, this.TakeAttackCooldownTicks(state));

        if (rangedDef is not null)
        {
            CombatStrikeEvaluation rangedEval = ToolUsagePolicy.EvaluateCombatStrike(this.Rules, in activeSlot, state.Stats.DamageBonus);
            bool rangedCrit = _criticals.Roll(state);

            // Staffs (MagicFocus) scale with spell power + Arcane Focus; bows with physical attack + Bow Mastery (ADR-021 D4).
            float rangedScale = (rangedMastery.UsesSpellPower
                ? state.Stats.SpellPowerMultiplier
                : state.Stats.AttackMultiplier) * rangedMastery.DamageMultiplier;
            float finalRangedDmg = CombatRoll.ApplyCritical(rangedEval.Damage * rangedScale, rangedCrit, state.Stats.CritDamage);
            float baseProjSpeed = rangedDef.ProjectileSpeed * rangedMastery.ProjectileSpeedMultiplier;

            // ADR-052 long reach: a faster shot over the same flight time also carries further.
            float projSpeed = baseProjSpeed * (1f + state.Enchants.Fraction(EnchantEffect.ProjectileSpeedPercent));

            if (state.Bout is null && rangedEval.DurabilityLoss > 0f && _wear.WearActiveTool(state, in activeSlot, rangedEval.DurabilityLoss, out _))
            {
                _replicator.StageSlot(state, state.Session.SelectedHotbarSlot);
            }

            _combat.QueueSkillCast(attackerPos, aimDir, state.Session.PlayerNetworkId, AbilityInputEncoding.EncodePlayerProjectileCast(rangedDef.ProjectileArchetype));

            uint lifeTicks = (uint)Math.Max(12, MathF.Ceiling(rangedDef.AttackRange / baseProjSpeed * _tickRate));
            _ = _projectiles.Spawn(
                state.Session.PlayerNetworkId,
                state.Session.ConnectionId,
                fromPlayer: true,
                shooter: attackerPos,
                attackerPos + (aimDir * 10f),
                aimDir * projSpeed,
                rangedDef.ProjectileArchetype,
                finalRangedDmg,
                rangedCrit,
                lifeTicks,
                isWeaponShot: true,
                boutId: state.Bout?.BoutId ?? 0U,
                damageKind: rangedMastery.UsesSpellPower ? DamageKind.Magical : DamageKind.Physical);
            return false;
        }

        // The swing is seen whether it meets anything or not; a shot is seen by its cast.
        this.Show(state, PlayerAct.Swing, in activeSlot);

        if (hitCount == 0)
        {
            if (state.Bout is not null)
            {
                return false;
            }

            _swing.SwingAtWorld(state, attackerPos, aimDir, in activeSlot);
            return false;
        }

        CombatStrikeEvaluation combatEval = ToolUsagePolicy.EvaluateCombatStrike(this.Rules, in activeSlot, state.Stats.DamageBonus);
        MeleeMasteryBonus meleeMastery = SkillMasteryPolicy.EvaluateMelee(this.Rules, _tables.Skills, in activeSlot, state.Progression);
        bool isCrit = combatEval.Outcome == ToolStrikeOutcome.Optimal &&
            _criticals.RollMelee(state, meleeMastery);
        float finalDamage = CombatRoll.ApplyCritical(combatEval.Damage * state.Stats.AttackMultiplier * meleeMastery.DamageMultiplier, isCrit, state.Stats.CritDamage);

        if (state.Bout is not null)
        {
            // No wear in a duel.
            _ = this.StrikeOpponentsInArc(state, attackerPos, aimDir, meleeReach, 1.05f, finalDamage, isCrit, 135f, weaponStrike: true, DamageKind.Physical);
            return false;
        }

        bool anyDamaged = _combat.ApplyMonsterHits(state, attackerPos, aimDir, _hitScratch.AsSpan(0, hitCount), finalDamage, isCrit, knockbackSpeed: 135f, weaponStrike: true);

        if (anyDamaged &&
            combatEval.DurabilityLoss > 0f &&
            _wear.WearActiveTool(state, in activeSlot, combatEval.DurabilityLoss, out _))
        {
            _replicator.StageSlot(state, state.Session.SelectedHotbarSlot);
        }

        return false;
    }

    // Aimed where the click was, with what the hand held before it was used up.
    private void Show(PlayerState state, PlayerAct act, in ItemSlot held) =>
        _acts.Tell(state, act, state.PendingAttackAim, (ushort)held.ItemId);

    private bool TryHoldAttack(PlayerState state)
    {
        uint window = (uint)MathF.Ceiling(AttackInputBuffer.Seconds * _tickRate);
        if (_cooldowns.RemainingTicks(state.Entity, AbilityIds.Attack) > window)
        {
            return false;
        }

        state.HeldAttackSlot = state.Session.SelectedHotbarSlot;
        return true;
    }

    private uint TakeAttackCooldownTicks(PlayerState state) => TakeAttackCooldownTicks(_tickRate, state, _needs);

    /// <summary>
    /// The ticks of the cooldown this swing starts. A cooldown is whole ticks, so the share of a tick left over goes to
    /// the next swing and the average interval is exact.
    /// </summary>
    internal static uint TakeAttackCooldownTicks(int tickRate, PlayerState state, NeedsService needs)
    {
        float exact = needs.ScaleAttackCooldown(state.Entity, SwingInterval.Ticks(tickRate, state.Stats.AttackSpeedMultiplier));
        float owed = exact + state.AttackCooldownCarry;
        uint ticks = (uint)owed;
        state.AttackCooldownCarry = owed - ticks;
        return ticks;
    }

    /// <summary>Fills <c>_hitScratch</c> with the monsters a melee swing reaches; returns how many.</summary>
    private int FindMeleeTargets(PlayerState state, in ItemSlot activeSlot, Vector2 attackerPos, Vector2 aimDir, out float meleeReach)
    {
        meleeReach = 0f;
        float meleeRange = MeleeStrikeRangePx;
        if (!activeSlot.IsEmpty && this.Rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? meleeDef) && (meleeDef.Capabilities & ToolCapabilities.MeleeWeapon) != 0)
        {
            meleeRange = Math.Clamp(meleeDef.AttackRange, MeleeStrikeRangePx, 96f);
        }

        if (state.Bout is not null)
        {
            meleeReach = meleeRange;
            return this.CollectOpponentsInArc(state, attackerPos, aimDir, meleeRange, 1.05f);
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

        // What cannot be struck is left out before the swing decides what it strikes and what it costs.
        int reachable = 0;
        for (int i = 0; i < hitCount; i++)
        {
            if (_combat.CanReach(attackerPos, _hitScratch[i]))
            {
                _hitScratch[reachable++] = _hitScratch[i];
            }
        }

        return reachable;
    }

    /// <summary>Gets how many players of the other side a fighter's swing reaches.</summary>
    private int CollectOpponentsInArc(PlayerState state, Vector2 origin, Vector2 aimDir, float radius, float halfAngle)
    {
        BoutFighter bout = state.Bout!;
        HitboxQuery.QueryArc(_simulation, origin, aimDir, radius, halfAngle, _damagedScratch, out int count, _playerLayer, state.Entity);
        int reached = 0;
        for (int i = 0; i < bout.OpponentCount; i++)
        {
            reached += this.IsReached(state, bout.OpponentAt(i), origin, radius, _damagedScratch.AsSpan(0, count)) ? 1 : 0;
        }

        return reached;
    }

    /// <summary>Strikes every player of the other side in the arc; writes those hurt into <c>_hitScratch</c> and returns how many.</summary>
    private int StrikeOpponentsInArc(
        PlayerState state,
        Vector2 origin,
        Vector2 aimDir,
        float radius,
        float halfAngle,
        float damage,
        bool isCritical,
        float knockbackSpeed,
        bool weaponStrike,
        DamageKind kind)
    {
        BoutFighter bout = state.Bout!;
        HitboxQuery.QueryArc(_simulation, origin, aimDir, radius, halfAngle, _damagedScratch, out int count, _playerLayer, state.Entity);
        int struck = 0;
        for (int i = 0; ReferenceEquals(state.Bout, bout) && i < bout.OpponentCount; i++)
        {
            PlayerState opponent = bout.OpponentAt(i);
            Entity entity = opponent.Entity;
            if (this.IsReached(state, opponent, origin, radius, _damagedScratch.AsSpan(0, count)) &&
                _host.StrikeOpponent(state, opponent, origin, aimDir, damage, isCritical, knockbackSpeed, weaponStrike, kind))
            {
                _hitScratch[struck++] = entity;
            }
        }

        return struck;
    }

    // The arc test of a swing; the explicit click counts in reach, as on monsters.
    private bool IsReached(PlayerState state, PlayerState opponent, Vector2 origin, float radius, ReadOnlySpan<Entity> inArc)
    {
        Entity target = opponent.Entity;
        if (opponent.Bout is not { IsFighting: true } || !_combat.CanReach(origin, target))
        {
            return false;
        }

        for (int i = 0; i < inArc.Length; i++)
        {
            if (inArc[i] == target)
            {
                return true;
            }
        }

        return state.PendingAttackTargetId != 0UL &&
            _simulation.TryGetEntityByNetworkId(state.PendingAttackTargetId, out Entity clicked) && clicked == target &&
            _simulation.Entities.HasTransform(target) &&
            Vector2.DistanceSquared(origin, _simulation.Entities.GetTransform(target).Position) <= radius * radius;
    }

    private void UseSkill(PlayerState state, ushort skillId)
    {
        if (state.Bout is { IsFighting: false })
        {
            return;
        }

        byte rank = state.Progression.GetSkillRank(skillId);
        if (rank == 0 || !IsSkillEquipped(state.Progression, skillId) || !_tables.Skills.TryGet(skillId, out SkillDefinition? skillDef))
        {
            return;
        }

        uint abilityId = AbilityIds.SkillBase + skillId;
        if (!_cooldowns.IsReady(state.Entity, AbilityIds.ActionLock) ||
            !_cooldowns.IsReady(state.Entity, abilityId))
        {
            return;
        }

        // Asked before anything is spent: a refused dash costs nothing.
        if (_simulation.Entities.GetAttachmentStore<StatusEffectBuffer>().TryGet(state.Entity, out StatusEffectBuffer? statuses) &&
            StatusFold.ForbidsCast(skillDef.MovesCaster, statuses.ActiveControlMask))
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
        // A skill that is cast stands the player up and gives up protection; a press that casts nothing does neither (ADR-124 D3).
        _host.Wake(state);
        _host.EndProtection(state);
        _cooldowns.Start(state.Entity, abilityId, (uint)Math.Max(1, MathF.Ceiling(spec.CooldownSeconds * _tickRate)));
        uint castLockTicks = (uint)Math.Max(1, MathF.Ceiling(spec.CastLockSeconds * _tickRate));
        _cooldowns.Start(state.Entity, AbilityIds.ActionLock, castLockTicks);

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
            uint terrain = _simulation.Entities.HasCollider(state.Entity) ? _simulation.Entities.GetCollider(state.Entity).Mask : uint.MaxValue;
            Vector2 landing = _combat.ComputeDashLanding(pos, aimDir, dashDist, terrain);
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
            _host.MarkDirty(state, inventoryChanged: false);
            return;
        }

        ItemSlot activeSlot = state.Session.SelectedHotbarSlot < state.Inventory.Capacity
            ? state.Inventory.GetSlot(state.Session.SelectedHotbarSlot)
            : ItemSlot.Empty;
        float weaponBase = ToolUsagePolicy.EvaluateCombatStrike(this.Rules, in activeSlot, state.Stats.DamageBonus).Damage;
        float basePower = skillDef.ScalingMode == SkillScalingMode.ArcaneSpell
            ? MathF.Max(weaponBase, (20f + (state.Stats.MaxMana * 0.22f)) * (1f + state.Stats.DamageBonus)) * state.Stats.SpellPowerMultiplier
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

            float volleyProcChance = skillDef.ProcChanceAt(in spec);
            for (int p = 0; p < count; p++)
            {
                float t = count == 1 ? 0f : ((p / (float)(count - 1)) - 0.5f);
                float angle = baseAngle + (t * spreadTotal);
                Vector2 dir = new(MathF.Cos(angle), MathF.Sin(angle));
                bool projCrit = _criticals.Roll(state, skillBonusCrit);
                float projDamage = CombatRoll.ApplyCritical(skillDamage, projCrit, state.Stats.CritDamage);
                _ = _projectiles.Spawn(
                    state.Session.PlayerNetworkId,
                    state.Session.ConnectionId,
                    fromPlayer: true,
                    shooter: pos,
                    pos + (dir * 10f),
                    dir * speed,
                    visual,
                    projDamage,
                    isCritical: projCrit,
                    lifeTicks,
                    skillDef.ProcEffectKey,
                    volleyProcChance,
                    spec.ProcLevel,
                    boutId: state.Bout?.BoutId ?? 0U,
                    damageKind: skillDef.ScalingMode == SkillScalingMode.ArcaneSpell ? DamageKind.Magical : DamageKind.Physical);
            }

            _host.MarkDirty(state, inventoryChanged: false);
            return;
        }

        float hitAngle = skillDef.EffectKind is SkillEffectKind.GroundNova or SkillEffectKind.DashStrike
            ? MathF.PI
            : spec.HalfAngleRad;
        if (state.Bout is not null)
        {
            if (this.CollectOpponentsInArc(state, castCenter, aimDir, spec.Radius, hitAngle) > 0)
            {
                bool duelCrit = _criticals.Roll(state, skillBonusCrit);
                DamageKind kind = skillDef.ScalingMode == SkillScalingMode.ArcaneSpell ? DamageKind.Magical : DamageKind.Physical;
                int struck = this.StrikeOpponentsInArc(
                    state, castCenter, aimDir, spec.Radius, hitAngle,
                    CombatRoll.ApplyCritical(skillDamage, duelCrit, state.Stats.CritDamage), duelCrit, skillDef.KnockbackSpeed, weaponStrike: false, kind);
                if (struck > 0 && state.Bout is not null)
                {
                    _host.ApplySkillProcToMonsters(state, skillDef, in spec, _hitScratch.AsSpan(0, struck));
                }
            }

            _host.MarkDirty(state, inventoryChanged: false);
            return;
        }

        HitboxQuery.QueryArc(_simulation, castCenter, aimDir, spec.Radius, hitAngle, _hitScratch, out int hitCount, _monsterLayer, state.Entity);
        if (hitCount > 0)
        {
            ReadOnlySpan<Entity> hits = _hitScratch.AsSpan(0, hitCount);
            bool hitCrit = _criticals.Roll(state, skillBonusCrit);
            float hitDamage = CombatRoll.ApplyCritical(skillDamage, hitCrit, state.Stats.CritDamage);
            _ = _combat.ApplyMonsterHits(state, castCenter, aimDir, hits, hitDamage, isCritical: hitCrit, knockbackSpeed: skillDef.KnockbackSpeed, _damagedScratch, out int damagedCount);
            if (damagedCount > 0)
            {
                _host.ApplySkillProcToMonsters(state, skillDef, in spec, _damagedScratch.AsSpan(0, damagedCount));
            }
        }

        _host.MarkDirty(state, inventoryChanged: false);
    }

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
