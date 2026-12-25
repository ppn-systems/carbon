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
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Attacks;
using Carbon.Combat.Cooldowns;
using Carbon.Combat.Hitboxes;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Entities;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Progression.Characters;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Application.World.Replication.Messages;
using Carbon.Items.Catalog.Tools;
using Carbon.Progression.Skills;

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

    /// <summary>Cooldown slot of fireworks (ADR-109 D5).</summary>
    public const uint FireworkAbilityId = 250U;

    /// <summary>Minimum melee reach; melee weapons may reach further (up to 96px).</summary>
    public const float MeleeStrikeRangePx = 56f;

    private readonly WorldSimulation _simulation;
    private readonly int _tickRate;
    private readonly uint _monsterLayer;
    private readonly uint _playerLayer;
    private readonly WorldTables _tables;
    private readonly IWorldClock _clock;
    private readonly OutboundTickBuffer _outbound;
    private readonly CombatService _combat;
    private readonly ProjectileService _projectiles;
    private readonly PropHarvestService _props;
    private readonly InventoryService _inventory;
    private readonly NeedsService _needs;
    private readonly StaminaService _stamina;
    private readonly IPlayerActionContext _host;
    private readonly IGameplayEntropy _entropy;
    private readonly EquipmentWearService _wear;
    private readonly IWornGear _gear;
    private readonly PlayerActs _acts;
    private readonly StatusEffectService? _statusEffects;
    private readonly Func<Carbon.Progression.Config.ProgressionConfig> _progression;
    private readonly Entity[] _hitScratch = new Entity[32];
    private readonly Entity[] _damagedScratch = new Entity[32];

    /// <summary>Initializes a new instance of the <see cref="PlayerActionService"/> class.</summary>
    public PlayerActionService(
        WorldSimulation simulation,
        int tickRate,
        uint monsterLayer,
        uint playerLayer,
        WorldTables tables,
        IWorldClock clock,
        OutboundTickBuffer outbound,
        CombatService combat,
        ProjectileService projectiles,
        PropHarvestService props,
        InventoryService inventory,
        NeedsService needs,
        StaminaService stamina,
        IPlayerActionContext host,
        IGameplayEntropy entropy,
        EquipmentWearService wear,
        IWornGear gear,
        PlayerActs acts,
        StatusEffectService? statusEffects = null,
        Func<Carbon.Progression.Config.ProgressionConfig>? progression = null)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _tickRate = tickRate;
        _monsterLayer = monsterLayer;
        _playerLayer = playerLayer;
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _combat = combat ?? throw new ArgumentNullException(nameof(combat));
        _projectiles = projectiles ?? throw new ArgumentNullException(nameof(projectiles));
        _props = props ?? throw new ArgumentNullException(nameof(props));
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _needs = needs ?? throw new ArgumentNullException(nameof(needs));
        _stamina = stamina ?? throw new ArgumentNullException(nameof(stamina));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
        _wear = wear ?? throw new ArgumentNullException(nameof(wear));
        _gear = gear ?? throw new ArgumentNullException(nameof(gear));
        _acts = acts ?? throw new ArgumentNullException(nameof(acts));
        _statusEffects = statusEffects;
        _progression = progression ?? (static () => Carbon.Progression.Config.ProgressionConfig.LoadShippedDefaults());
    }

    private ItemRules Rules => _tables.ItemRules;

    // The stats' chance is already capped; a skill tier's bonus comes on top of the cap.
    private bool RollCritical(PlayerState state, float skillTierBonus = 0f) =>
        this.RollCriticalAt(state, Math.Clamp(state.Stats.CritChance + skillTierBonus, 0f, 1f));

    private bool RollMeleeCritical(PlayerState state, MeleeMasteryBonus mastery) =>
        this.RollCriticalAt(state, mastery.TotalCritChance(state.Stats.CritChance, _progression().Caps.CritChance));

    private bool RollCriticalAt(PlayerState state, float chance)
    {
        ulong tick = _clock.CurrentTick;
        return CombatService.RollCriticalHit(chance, _entropy.KeyAt(tick), tick, state.Session.PlayerNetworkId, ++state.CombatRollNonce);
    }

    private ulong Tick => _clock.CurrentTick;

    private bool IsCooldownReady(Entity entity, uint abilityId) =>
        !_simulation.Entities.GetAttachmentStore<CooldownTracker>().TryGet(entity, out CooldownTracker? tracker) ||
        tracker.IsReady(abilityId, this.Tick);

    private void StartCooldown(Entity entity, uint abilityId, uint durationTicks) =>
        _simulation.Entities.GetAttachmentStore<CooldownTracker>()
            .GetOrAdd(entity, static () => new CooldownTracker())
            .StartCooldown(abilityId, this.Tick, durationTicks);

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

            if (!this.IsCooldownReady(state.Entity, AttackAbilityId))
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

        if (!this.IsCooldownReady(state.Entity, ActionLockAbilityId))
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

        int eatingBefore = state.EatingSlot;
        if (this.TryUseConsumable(state, in activeSlot))
        {
            if (eatingBefore < 0 && state.EatingSlot >= 0)
            {
                this.ShowUse(state, in activeSlot, isMeal: true);
            }

            return false;
        }

        // Attacking, harvesting or building stands a resting player up (eating does not), and gives up protection (ADR-124 D3).
        _host.Wake(state);
        _host.EndProtection(state);

        if (!this.IsCooldownReady(state.Entity, AttackAbilityId))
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
            this.StartCooldown(state.Entity, AttackAbilityId, this.TakeAttackCooldownTicks(state));
            if (_host.UsePlaceable(state, attackerPos, activeSlot, placeable))
            {
                this.ShowUse(state, in activeSlot, isMeal: false);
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
        bool connects = rangedDef is not null || hitCount > 0 || (state.Bout is null && _props.HasStrikeTarget(state, attackerPos, aimDir));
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
        this.StartCooldown(state.Entity, AttackAbilityId, this.TakeAttackCooldownTicks(state));

        if (rangedDef is not null)
        {
            CombatStrikeEvaluation rangedEval = ToolUsagePolicy.EvaluateCombatStrike(this.Rules, in activeSlot, state.Stats.DamageBonus);
            bool rangedCrit = this.RollCritical(state);

            // Staffs (MagicFocus) scale with spell power + Arcane Focus; bows with physical attack + Bow Mastery (ADR-021 D4).
            float rangedScale = (rangedMastery.UsesSpellPower
                ? state.Stats.SpellPowerMultiplier
                : state.Stats.AttackMultiplier) * rangedMastery.DamageMultiplier;
            float finalRangedDmg = CombatRoll.ApplyCritical(rangedEval.Damage * rangedScale, rangedCrit, state.Stats.CritDamage);
            float baseProjSpeed = rangedDef.ProjectileSpeed * rangedMastery.ProjectileSpeedMultiplier;

            // ADR-052 long reach: a faster shot over the same flight time also carries further.
            float projSpeed = baseProjSpeed * (1f + state.Enchants.Fraction(EnchantEffect.ProjectileSpeedPercent));

            if (state.Bout is null && rangedEval.DurabilityLoss > 0f && _wear.WearActiveTool(state, in activeSlot, rangedEval.DurabilityLoss, out ItemSlot degradedRanged))
            {
                _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(
                    state.Session.ConnectionId,
                    state.Session.SelectedHotbarSlot,
                    degradedRanged));
            }

            _combat.QueueSkillCast(attackerPos, aimDir, state.Session.PlayerNetworkId, AbilityInputEncoding.EncodePlayerProjectileCast(rangedDef.ProjectileArchetype));

            uint lifeTicks = (uint)Math.Max(12, MathF.Ceiling(rangedDef.AttackRange / baseProjSpeed * _tickRate));
            _ = _projectiles.Spawn(
                state.Session.PlayerNetworkId,
                state.Session.ConnectionId,
                fromPlayer: true,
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

            _props.SwingAtWorld(state, attackerPos, aimDir, in activeSlot);
            return false;
        }

        CombatStrikeEvaluation combatEval = ToolUsagePolicy.EvaluateCombatStrike(this.Rules, in activeSlot, state.Stats.DamageBonus);
        MeleeMasteryBonus meleeMastery = SkillMasteryPolicy.EvaluateMelee(this.Rules, _tables.Skills, in activeSlot, state.Progression);
        bool isCrit = combatEval.Outcome == ToolStrikeOutcome.Optimal &&
            this.RollMeleeCritical(state, meleeMastery);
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
            _wear.WearActiveTool(state, in activeSlot, combatEval.DurabilityLoss, out ItemSlot degradedCombatSlot))
        {
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(
                state.Session.ConnectionId,
                state.Session.SelectedHotbarSlot,
                degradedCombatSlot));
        }

        return false;
    }

    // Aimed where the click was, with what the hand held before it was used up.
    private void Show(PlayerState state, PlayerAct act, in ItemSlot held) =>
        _acts.Tell(state, act, state.PendingAttackAim, (ushort)held.ItemId);

    private void ShowUse(PlayerState state, in ItemSlot held, bool isMeal)
    {
        _ = this.Rules.Items.TryGet(held.ItemId, out ItemArchetype? item);
        _ = this.Rules.ItemCatalog.TryGet(held.ItemId, out ItemCatalogEntry? entry);
        this.Show(state, ItemActRules.OfHeld(item, entry, isMeal), in held);
    }

    private bool TryHoldAttack(PlayerState state)
    {
        uint window = (uint)MathF.Ceiling(AttackInputBuffer.Seconds * _tickRate);
        if (!_simulation.Entities.GetAttachmentStore<CooldownTracker>().TryGet(state.Entity, out CooldownTracker? tracker) ||
            tracker.GetRemainingTicks(AttackAbilityId, this.Tick) > window)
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
        float exact = needs.ScaleAttackCooldown(state.Entity, GetAttackCooldownTicks(tickRate, state.Stats.AttackSpeedMultiplier));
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

    /// <summary>
    /// Attack and tool swing cooldown: the base <c>max(10, tickRate / 2)</c> ticks divided by the attack speed multiplier
    /// (capped by <c>progression.json</c>), never below 5 ticks. Not rounded: see <see cref="TakeAttackCooldownTicks(int, PlayerState, NeedsService)"/>.
    /// </summary>
    /// <param name="tickRate">Simulation tick rate.</param>
    /// <param name="attackSpeedMultiplier">Derived attack speed.</param>
    /// <returns>Cooldown ticks.</returns>
    public static float GetAttackCooldownTicks(int tickRate, float attackSpeedMultiplier)
    {
        float baseTicks = Math.Max(10, tickRate / 2);
        float speed = attackSpeedMultiplier >= 1f ? attackSpeedMultiplier : 1f;
        return MathF.Max(5f, baseTicks / speed);
    }

    private void StartConsumableWait(Entity entity, ItemArchetype item)
    {
        if (this.Rules.ItemCatalog.TryGet(item.Id, out ItemCatalogEntry? entry))
        {
            float seconds = ConsumableCooldown.SecondsAfter(ConsumableRules.UseOf(item, entry));
            if (seconds > 0f)
            {
                this.StartCooldown(entity, ConsumableAbilityId, (uint)Math.Max(15, (int)MathF.Round(_tickRate * seconds)));
            }
        }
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

        if (def.Firework > 0)
        {
            this.LaunchFirework(state, def);
            return true;
        }

        if (!this.IsCooldownReady(state.Entity, ConsumableAbilityId))
        {
            return true;
        }

        // Nothing happens and no wait starts; the client says why before it sends.
        if (_host.IsTreasureMapOutOfPlace(def.Id))
        {
            return true;
        }

        // The client starts the wait when it sends, so it starts here whether the item is then used or refused.
        this.StartConsumableWait(state.Entity, def);

        if (_host.TryUseTamingTreat(state, def.Id))
        {
            return true;
        }

        if (_host.TryUseTreasureMap(state, def.Id))
        {
            // The map leaves the bag when a hiding place is found, not here (ADR-088).
            return true;
        }

        if (def.UnlocksSkillId > 0)
        {
            _ = this.TryUseSkillScroll(state, def);
            return true;
        }

        if (def.ResetsAttributes)
        {
            if (!_host.TryResetAttributesFromConsumable(state))
            {
                return true;
            }
        }
        else if (def.StartsDefence)
        {
            if (!_host.TryStartDefence(state))
            {
                return true;
            }
        }
        else if (def.TriggersHomeRecall)
        {
            if (!_host.TryRequestHomeRecall(state))
            {
                return false;
            }
        }
        else
        {
            if (!this.ApplyConsumableEffects(state, def))
            {
                return false;
            }
        }

        state.IsStatsDirty = true;
        this.ShowUse(state, in activeSlot, isMeal: false);

        if (!state.IsCreative || !def.ResetsAttributes)
        {
            _ = state.Inventory.TryConsumeOne(state.Session.SelectedHotbarSlot, out ItemSlot updatedSlot);
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, state.Session.SelectedHotbarSlot, updatedSlot));
        }

        _host.RecordItemDiscovered(state, def.Id);
        _host.MarkDirty(state, inventoryChanged: !state.IsCreative || !def.ResetsAttributes);
        return true;
    }

    // ADR-109 D5: one-use, only for the eyes; everyone who can see the player sees it.
    private void LaunchFirework(PlayerState state, ItemArchetype def)
    {
        if (!this.IsCooldownReady(state.Entity, FireworkAbilityId) ||
            !state.Inventory.TryConsumeOne(state.Session.SelectedHotbarSlot, out ItemSlot updated))
        {
            return;
        }

        this.StartCooldown(state.Entity, FireworkAbilityId, (uint)Math.Ceiling(_tickRate * _host.FireworkCooldownSeconds));
        _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, state.Session.SelectedHotbarSlot, updated));
        _host.RecordItemDiscovered(state, def.Id);
        _host.MarkDirty(state, inventoryChanged: true);
        _combat.QueueSkillCast(
            _simulation.Entities.GetTransform(state.Entity).Position,
            -Vector2.UnitY,
            state.Session.PlayerNetworkId,
            AbilityInputEncoding.EncodeFireworkCast(def.Firework));
    }

    /// <summary>
    /// What a potion drunk or a meal finished gives: the restores, then the cleansing and the effect of the item. Returns
    /// false when the item had nothing to give.
    /// </summary>
    public bool ApplyConsumableEffects(PlayerState state, ItemArchetype def, float restoreScale = 1f)
    {
        bool restored = this.ApplyConsumableRestores(state, def, restoreScale);
        bool hasStatusGrant = !string.IsNullOrEmpty(def.GrantsStatusEffect);
        bool hasCleanses = def.CleansesStatusEffects.Count > 0;
        if (_statusEffects is not null)
        {
            for (int i = 0; i < def.CleansesStatusEffects.Count; i++)
            {
                _ = _statusEffects.RemoveByKey(state.Entity, def.CleansesStatusEffects[i]);
            }

            if (hasStatusGrant)
            {
                byte level = (byte)Math.Clamp(def.GrantsStatusLevel, 1, byte.MaxValue);
                _ = _statusEffects.Apply(
                    state.Entity,
                    def.GrantsStatusEffect!,
                    StatusSource.Food,
                    (ushort)def.Id,
                    def.GrantsStatusDurationSeconds,
                    level);
            }
        }

        return restored || hasStatusGrant || hasCleanses;
    }

    /// <summary>Applies a consumable's HP/MP/stamina restores; returns false when nothing could be restored.</summary>
    private bool ApplyConsumableRestores(PlayerState state, ItemArchetype def, float restoreScale = 1f)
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
            (state.Progression.IsTrainingSkill && state.Progression.TrainingSkillId == skillId))
        {
            return false;
        }

        if (!_tables.Skills.TryGet(skillId, out SkillDefinition? skillDef) ||
            !skillDef.IsAllowedForRace(state.SourceCharacter.Look.RaceId))
        {
            return false;
        }

        byte curRank = state.Progression.GetSkillRank(skillId);
        if (curRank >= skillDef.MaxRank)
        {
            return false;
        }

        byte targetRank = (byte)(curRank + 1);
        if (!_progression().SkillTraining.TryGetScaled(targetRank, skillDef.TrainingTier, out ulong reqPower, out _, out _, out _, out int scrollCost))
        {
            return false;
        }

        if (!state.IsCreative && state.Power < reqPower)
        {
            return false;
        }

        int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
        if (!state.IsCreative)
        {
            int available = 0;
            for (int i = 0; i < bagLimit; i++)
            {
                ItemSlot slot = state.Inventory.GetSlot(i);
                if (!slot.IsEmpty && slot.ItemId == def.Id)
                {
                    available += slot.Quantity;
                }
            }

            if (available < scrollCost)
            {
                return false;
            }

            int remaining = scrollCost;
            ushort heldIdx = state.Session.SelectedHotbarSlot;
            if (heldIdx < bagLimit)
            {
                remaining -= this.ConsumeScrollsFromSlot(state, heldIdx, def.Id, remaining);
            }

            for (ushort i = 0; i < bagLimit && remaining > 0; i++)
            {
                if (i == heldIdx)
                {
                    continue;
                }

                remaining -= this.ConsumeScrollsFromSlot(state, i, def.Id, remaining);
            }
        }

        state.Progression.SetSkillRank(skillId, targetRank);
        if (curRank == 0 && !skillDef.IsPassive)
        {
            _ = state.Progression.TryAutoAssignSkill(skillId);
        }

        _gear.RecomputeDerivedStats(state);
        state.IsStatsDirty = true;

        _host.RecordItemDiscovered(state, def.Id);
        _host.MarkDirty(state, inventoryChanged: !state.IsCreative);

        if (_simulation.Entities.HasTransform(state.Entity))
        {
            Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
            _combat.QueueSkillCast(pos, Vector2.UnitX, state.Session.PlayerNetworkId, (byte)skillId, skillRank: targetRank);
        }

        return true;
    }

    private int ConsumeScrollsFromSlot(PlayerState state, ushort slotIndex, uint itemId, int needed)
    {
        ItemSlot slot = state.Inventory.GetSlot(slotIndex);
        if (slot.IsEmpty || slot.ItemId != itemId || needed <= 0)
        {
            return 0;
        }

        int take = Math.Min(needed, slot.Quantity);
        int left = slot.Quantity - take;
        ItemSlot updated = left > 0 ? slot with { Quantity = left } : ItemSlot.Empty;
        state.Inventory.SetSlot(slotIndex, in updated);
        _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, slotIndex, updated));
        return take;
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
        // A skill that is cast stands the player up and gives up protection; a press that casts nothing does neither (ADR-124 D3).
        _host.Wake(state);
        _host.EndProtection(state);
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
                bool duelCrit = this.RollCritical(state, skillBonusCrit);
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
            bool hitCrit = this.RollCritical(state, skillBonusCrit);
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
