// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Entities;
using Carbon.Data.Registry;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Progression.Characters;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// What the player does with the held item and skills: swings and shots, skill casts, harvesting and picking up loot.
/// It predicts the pose and refuses what the server would, and the server decides the rest.
/// </summary>
internal sealed class ActionSession : SessionFeature
{
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly LocalPlayerState _local;
    private readonly SyncedItemCatalog _items;
    private readonly SyncedFoodCatalog _foods;
    private readonly SyncedSkillCatalog _skills;
    private readonly InventoryBag _bag;
    private readonly LocomotionSession _locomotion;
    private readonly StatusEffectState _statusEffects;
    private readonly TargetLock _target;
    private readonly LocalActionState _action;
    private readonly OwnActs _acts;
    private readonly FishingSession _fishing;
    private readonly PacketOutbox _outbox;
    private readonly GameplayCommandSender _commands;
    private readonly SessionFeedback _feedback;
    private readonly Func<float> _buildReachTiles;

    /// <summary>Initializes the session.</summary>
    public ActionSession(
        ReplicatedWorld world,
        LocalAvatar avatar,
        LocalPlayerState local,
        SyncedItemCatalog items,
        SyncedFoodCatalog foods,
        SyncedSkillCatalog skills,
        InventoryBag bag,
        LocomotionSession locomotion,
        StatusEffectState statusEffects,
        TargetLock target,
        LocalActionState action,
        OwnActs acts,
        FishingSession fishing,
        PacketOutbox outbox,
        GameplayCommandSender commands,
        SessionFeedback feedback,
        Func<float> buildReachTiles)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _foods = foods ?? throw new ArgumentNullException(nameof(foods));
        _skills = skills ?? throw new ArgumentNullException(nameof(skills));
        _bag = bag ?? throw new ArgumentNullException(nameof(bag));
        _locomotion = locomotion ?? throw new ArgumentNullException(nameof(locomotion));
        _statusEffects = statusEffects ?? throw new ArgumentNullException(nameof(statusEffects));
        _target = target ?? throw new ArgumentNullException(nameof(target));
        _action = action ?? throw new ArgumentNullException(nameof(action));
        _acts = acts ?? throw new ArgumentNullException(nameof(acts));
        _fishing = fishing ?? throw new ArgumentNullException(nameof(fishing));
        _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
        _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
        _buildReachTiles = buildReachTiles ?? throw new ArgumentNullException(nameof(buildReachTiles));
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TryTriggerPrimaryAction(Vector2 aimWorldPosition, out (int ChunkX, int ChunkY) invalidatedChunk)
    {
        invalidatedChunk = default;
        if (!_outbox.CanSend || _locomotion.IsAboardNow() || _locomotion.IsRidingNow())
        {
            return false;
        }

        if (this.IsPotionCooling())
        {
            return false;
        }

        Vector2 pos = _avatar.Position;
        Vector2 delta = aimWorldPosition - pos;
        _action.AimDirection = delta.LengthSquared() > 1e-4f ? Vector2.Normalize(delta) : Vector2.UnitX;
        _action.Facing = _action.AimDirection;

        ItemSlot activeSlot;
        ItemArchetype? archetype = null;
        bool hasArchetype;
        ulong targetNetId;
        float mana;
        bool onActionLock;
        lock (_world.Gate)
        {
            activeSlot = _bag.Container.GetSlot(_bag.SelectedSlot);
            hasArchetype = activeSlot.ItemId > 0 && _items.Rules.Items.TryGet(activeSlot.ItemId, out archetype);
            if (!hasArchetype)
            {
                archetype = null;
            }

            targetNetId = _target.NetworkId;
            onActionLock = _local.Waits.LockRemaining > 0.02f;
            mana = _local.Vitals.Mana;
        }

        // ADR-083: a rod pointed at water casts, and the same action reels the line in; on land it swings like any tool.
        if (hasArchetype && archetype is not null && (archetype.Capabilities & ToolCapabilities.Fishing) != 0 &&
            _world.ChunkWorld is { } water && _fishing.TryAct(aimWorldPosition, water))
        {
            return false;
        }

        if (hasArchetype && archetype is { Category: ItemCategory.Consumable })
        {
            if (archetype.ResetsAttributes)
            {
                bool hasAllocatedSteps;
                lock (_world.Gate)
                {
                    hasAllocatedSteps = _local.Growth.Progression.GetTotalSpentAttributePoints() > 0;
                }

                if (!hasAllocatedSteps)
                {
                    _feedback.Notify(HudNotice.Warning(GameText.Get("character.respec_nothing_to_reset")));

                    return false;
                }
            }
        }
        else if (onActionLock)
        {
            return false;
        }

        // ADR-033 amendment: a melee, tool or bare-hand whiff is free, so only the server knows whether an exhausted swing
        // connects (refused, the bar flashes from StaminaStatusSync) or whiffs. A shot always pays, so it is refused here.
        if (hasArchetype && archetype is { ProjectileSpeed: > 0f } &&
            _locomotion.RefuseSwingWhileExhausted(archetype))
        {
            return false;
        }

        bool shortOfMana = false;
        if (hasArchetype && archetype is not null)
        {
            lock (_world.Gate)
            {
                shortOfMana = IsShortOfMana(archetype, _skills.Current, _local.Growth.Progression, mana);
            }
        }

        if (shortOfMana)
        {
            _feedback.Notify(HudNotice.Warning(GameText.Get("hud.not_enough_mana")));

            return false;
        }

        _acts.BeginPrimaryAction(archetype, activeSlot.ItemId);

        byte slot = _bag.SelectedSlot;
        _avatar.RecordSwing(aimWorldPosition, Stopwatch.GetElapsedTime(0).TotalSeconds);
        _ = _commands.SendAttackInputAsync(targetNetId, aimWorldPosition, slot);
        // The wait starts with the send: the server's word of it comes only with the next stats.
        float wait = archetype is null ? 0f : ItemUseRules.WaitAfter(_items, _foods, archetype.Id);
        if (wait > 0f)
        {
            lock (_world.Gate)
            {
                _local.Waits.Cooldowns[ItemUseRules.PotionWaitId] = wait;
            }
        }

        if (activeSlot.Quantity > 0 && hasArchetype && archetype is { Category: ItemCategory.Placeable or ItemCategory.Tool })
        {
            Vector2 playerPos = _avatar.Position;
            bool inReach = archetype.Category == ItemCategory.Placeable
                ? IsPlacementInReach(playerPos, aimWorldPosition, _avatar.TileSize, _buildReachTiles())
                : IsToolStrikeInReach(playerPos, aimWorldPosition, _avatar.TileSize);
            if (inReach)
            {
                int aimTx = (int)MathF.Floor(aimWorldPosition.X / _avatar.TileSize);
                int aimTy = (int)MathF.Floor(aimWorldPosition.Y / _avatar.TileSize);
                invalidatedChunk = (Chunk2D.ToChunkCoord(aimTx), Chunk2D.ToChunkCoord(aimTy));
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets whether a placement aimed at <paramref name="aimWorldPosition"/> is within build reach, measured as the server
    /// measures it: from the player to the aimed tile's centre.
    /// </summary>
    internal static bool IsPlacementInReach(Vector2 playerPos, Vector2 aimWorldPosition, float tileSize, float reachTiles) =>
        new ThingReach(reachTiles, ReachMeasure.ToTileCentre).Covers(
            playerPos,
            tileSize,
            (int)MathF.Floor(aimWorldPosition.X / tileSize),
            (int)MathF.Floor(aimWorldPosition.Y / tileSize));

    /// <summary>
    /// Returns whether a tool swing aimed at <paramref name="aimWorldPosition"/> reaches the aimed tile, measured as the
    /// server measures it (<see cref="ToolReach"/>: player centre to tile centre), so the client never predicts a strike
    /// the server refuses.
    /// </summary>
    public static bool IsToolStrikeInReach(Vector2 playerPos, Vector2 aimWorldPosition, float tileSize) =>
        ToolReach.IsWithin(playerPos, (int)MathF.Floor(aimWorldPosition.X / tileSize), (int)MathF.Floor(aimWorldPosition.Y / tileSize), tileSize);

    /// <summary>
    /// Returns whether a shot of <paramref name="weapon"/> costs more than <paramref name="mana"/> with the mastery the
    /// server told, as the server charges it.
    /// </summary>
    public static bool IsShortOfMana(
        ItemArchetype weapon,
        DefinitionRegistry<ushort, SkillDefinition> skills,
        CharacterProgressionState progression,
        float mana) =>
        weapon is { ProjectileSpeed: > 0f, AttackManaCost: > 0f } &&
        mana < SkillMasteryPolicy.EvaluateRanged(weapon, skills, progression).ShotManaCost(weapon.AttackManaCost);

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TryCastSkill(ushort skillId, Vector2 aimWorldPosition)
    {
        byte abilityCode = AbilityInputEncoding.EncodeSkill(skillId);
        if (abilityCode == 0 || // the code of hotbar slot 1: sending it would use that item
            !_outbox.CanSend ||
            !_skills.Current.TryGet(skillId, out SkillDefinition? skillDef) ||
            skillDef is null)
        {
            return false;
        }

        bool aboard = _locomotion.IsAboardNow();
        if (aboard || _locomotion.IsRidingNow())
        {
            _feedback.Notify(HudNotice.Warning(GameText.Get(aboard ? "hud.skills.no_cast_boat" : "hud.skills.no_cast_riding")));
            return false;
        }

        bool raceAllowed;
        byte rank;
        float currentMana;
        float maxMana;
        float maxStamina;
        float skillCd;
        float actionLock;
        lock (_world.Gate)
        {
            raceAllowed = SkillCatalog.CanRaceAccessSkill(skillDef, _local.Growth.RaceId, _local.Growth.Progression.UnlockedSkillMask);
            rank = _local.Growth.Progression.GetSkillRank(skillId);
            currentMana = _local.Vitals.Mana;
            maxMana = _local.Vitals.MaxMana;
            maxStamina = _local.Vitals.MaxStamina;
            skillCd = _local.Waits.Cooldowns.GetValueOrDefault(skillId);
            actionLock = _local.Waits.LockRemaining;
        }

        if (!raceAllowed)
        {
            return false;
        }

        if (rank == 0)
        {
            _feedback.Notify(HudNotice.Warning(GameText.Get("hud.skill_locked")));

            return false;
        }

        SkillSpec spec = skillDef.EvaluateRank(rank);
        if (skillCd > 0.05f || actionLock > 0.02f)
        {
            return false;
        }

        if (StatusFold.ForbidsCast(skillDef.MovesCaster, _statusEffects.ControlMask()))
        {
            _feedback.Notify(HudNotice.Warning(GameText.Get("hud.skills.no_cast_held")));
            return false;
        }

        float manaCost = spec.ComputeManaCost(maxMana);
        float staminaCost = spec.ComputeStaminaCost(maxStamina);
        if (currentMana < manaCost)
        {
            _feedback.Notify(HudNotice.Warning(GameText.Get("hud.not_enough_mana")));

            return false;
        }

        if (!_locomotion.TryPredictStaminaSpend(staminaCost))
        {
            return false;
        }

        lock (_world.Gate)
        {
            _local.Vitals.SpendMana(manaCost);
            _local.Waits.Predict(skillId, spec.CooldownSeconds, spec.CastLockSeconds);
        }

        Vector2 pos = _avatar.Position;
        Vector2 delta = aimWorldPosition - pos;
        Vector2 aimDir = delta.LengthSquared() > 1e-4f ? Vector2.Normalize(delta) : _action.Facing;

        uint heldItemId;
        ulong targetNetId;
        lock (_world.Gate)
        {
            heldItemId = _bag.Container.GetSlot(_bag.SelectedSlot).ItemId;
            targetNetId = _target.NetworkId;
        }

        _acts.Pose(
            ActionAnimationRules.MapSkillAnimKind(skillDef.AnimArchetype),
            heldItemId,
            aimDir,
            SkillVfx.ImpactDistance(pos, aimWorldPosition, skillDef, in spec));

        lock (_world.Gate)
        {
            SkillVfx.Emit(_feedback.Vfx, pos, aimWorldPosition, aimDir, skillDef, in spec);
        }

        _ = _commands.SendAttackInputAsync(targetNetId, aimWorldPosition, abilityCode);
        return true;
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TryHarvestNearbyProp(out (int ChunkX, int ChunkY) modifiedChunk)
    {
        modifiedChunk = default;
        if (!_outbox.CanSend || _locomotion.IsRidingNow())
        {
            return false;
        }

        Vector2 pos = _avatar.Position;
        int ptx = (int)MathF.Floor(pos.X / _avatar.TileSize);
        int pty = (int)MathF.Floor(pos.Y / _avatar.TileSize);

        bool found = false;
        int bestWx = 0;
        int bestWy = 0;
        float bestDistSq = float.MaxValue;
        MapProp bestProp = default;

        for (int dy = -2; dy <= 2; dy++)
        {
            for (int dx = -2; dx <= 2; dx++)
            {
                int wx = ptx + dx;
                int wy = pty + dy;
                if (_world.ChunkWorld!.Props.TryGetPropAt(wx, wy, out MapProp candidate) && !candidate.Destructibility.IsDestroyed)
                {
                    float distSq = Vector2.DistanceSquared(pos, candidate.WorldPosition);
                    if (distSq < bestDistSq)
                    {
                        bestDistSq = distSq;
                        bestWx = wx;
                        bestWy = wy;
                        bestProp = candidate;
                        found = true;
                    }
                }
            }
        }

        if (!found || this.IsActionLocked())
        {
            return false;
        }

        ItemSlot heldSlot;
        lock (_world.Gate)
        {
            heldSlot = _bag.Container.GetSlot(_bag.SelectedSlot);
        }

        if (_locomotion.RefuseSwingWhileExhausted(_items.Rules.Items.TryGet(heldSlot.ItemId, out ItemArchetype? held) ? held : null))
        {
            return false;
        }

        _acts.BeginAimed(PlayerAct.Swing, bestProp.WorldPosition - pos);

        _avatar.RecordHarvest(bestWx, bestWy, Stopwatch.GetElapsedTime(0).TotalSeconds);
        _ = _commands.SendPropHarvestAsync(bestWx, bestWy);
        modifiedChunk = (Chunk2D.ToChunkCoord(bestWx), Chunk2D.ToChunkCoord(bestWy));
        return true;
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TryPickupLoot(ulong lootNetworkId)
    {
        if (lootNetworkId == 0UL || !_outbox.CanSend)
        {
            return false;
        }

        _acts.Begin(PlayerAct.Pluck);
        _ = _commands.SendPickupLootAsync(lootNetworkId);
        return true;
    }

    // A click during the wait is ignored by the server, so nothing is played or sent.
    private bool IsPotionCooling()
    {
        lock (_world.Gate)
        {
            return _local.Waits.Cooldowns.GetValueOrDefault(ItemUseRules.PotionWaitId) > 0f &&
                ItemUseRules.WaitsForPotionCooldown(_items, _foods, _bag.Container.GetSlot(_bag.SelectedSlot).ItemId);
        }
    }

    private bool IsActionLocked()
    {
        lock (_world.Gate)
        {
            return _local.Waits.LockRemaining > 0.02f;
        }
    }

    /// <summary>Lets go of the pose and the combo.</summary>
    public void Forget()
    {
        lock (_world.Gate)
        {
            _action.Reset();
            _action.ResetCombo();
        }
    }
}
