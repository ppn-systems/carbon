// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.World;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// What the player does with the held item and skills: swings and shots, skill casts, harvesting and picking up loot.
/// It predicts the pose and refuses what the server would, and the server decides the rest.
/// </summary>
internal sealed class ActionSession
{
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly LocalPlayerState _local;
    private readonly SyncedItemCatalog _items;
    private readonly SyncedSkillCatalog _skills;
    private readonly InventorySession _inventory;
    private readonly LocomotionSession _locomotion;
    private readonly RemoteEntitySession _remotes;
    private readonly LocalActionState _action;
    private readonly FishingSession _fishing;
    private readonly SessionTransport _connection;
    private readonly GameplayCommandSender _commands;
    private readonly SessionFeedback _feedback;
    private readonly Func<float> _buildReachTiles;

    /// <summary>Initializes the session.</summary>
    public ActionSession(
        ReplicatedWorld world,
        LocalAvatar avatar,
        LocalPlayerState local,
        SyncedItemCatalog items,
        SyncedSkillCatalog skills,
        InventorySession inventory,
        LocomotionSession locomotion,
        RemoteEntitySession remotes,
        LocalActionState action,
        FishingSession fishing,
        SessionTransport connection,
        GameplayCommandSender commands,
        SessionFeedback feedback,
        Func<float> buildReachTiles)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _skills = skills ?? throw new ArgumentNullException(nameof(skills));
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _locomotion = locomotion ?? throw new ArgumentNullException(nameof(locomotion));
        _remotes = remotes ?? throw new ArgumentNullException(nameof(remotes));
        _action = action ?? throw new ArgumentNullException(nameof(action));
        _fishing = fishing ?? throw new ArgumentNullException(nameof(fishing));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
        _buildReachTiles = buildReachTiles ?? throw new ArgumentNullException(nameof(buildReachTiles));
    }

    private bool CanSend => _avatar.IsReady && _connection.Tcp is { IsConnected: true };

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TryTriggerPrimaryAction(Vector2 aimWorldPosition, out (int ChunkX, int ChunkY) invalidatedChunk)
    {
        invalidatedChunk = default;
        if (!this.CanSend || _locomotion.IsAboardNow() || _locomotion.IsRidingNow())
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
        bool skillUnlocked;
        ushort skillRank;
        ushort playerLevel;
        float food;
        float maxFood;
        float hp;
        float maxHp;
        float mana;
        float maxMana;
        float maxSta;
        bool onActionLock;
        lock (_world.Gate)
        {
            activeSlot = _inventory.Container.GetSlot(_inventory.SelectedSlot);
            hasArchetype = activeSlot.ItemId > 0 && _items.Rules.Items.TryGet(activeSlot.ItemId, out archetype);
            if (!hasArchetype)
            {
                archetype = null;
            }

            targetNetId = _remotes.LockedTargetNetworkId;
            onActionLock = _local.SkillActionLockRemaining > 0.02f;
            skillUnlocked = hasArchetype && archetype is { UnlocksSkillId: > 0 } &&
                (_local.Progression.IsSkillUnlocked(archetype.UnlocksSkillId) || _local.Progression.GetSkillRank(archetype.UnlocksSkillId) > 0);
            skillRank = 0;
            playerLevel = ushort.MaxValue;
            food = _local.Food;
            maxFood = _local.MaxFood;
            hp = _local.Health;
            maxHp = _local.MaxHealth;
            mana = _local.Mana;
            maxMana = _local.MaxMana;
            maxSta = _local.MaxStamina;
        }

        _ = skillRank;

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
                    hasAllocatedSteps = _local.Progression.GetTotalSpentAttributePoints() > 0;
                }

                if (!hasAllocatedSteps)
                {
                    _feedback.Notify(HudNotice.Warning(GameText.Get("character.respec_nothing_to_reset")));

                    return false;
                }
            }

            if (archetype.UnlocksSkillId > 0)
            {
                if (skillUnlocked)
                {
                    _feedback.Notify(HudNotice.Warning(GameText.Get("hud.skills.scroll_already_unlocked")));

                    return false;
                }

                if (!_skills.Current.TryGet(archetype.UnlocksSkillId, out SkillDefinition? scrollSkill) ||
                    scrollSkill is null ||
                    !scrollSkill.IsAllowedForRace(_local.RaceId) ||
                    playerLevel < scrollSkill.MinLevel)
                {
                    _feedback.Notify(HudNotice.Warning(GameText.Format("hud.skills.req_level", new TextArg("level", scrollSkill?.MinLevel ?? 1))));

                    return false;
                }
            }

            bool healsHp = archetype.HealHealth > 0f;
            bool healsMp = archetype.RestoreMana > 0f;
            bool healsStam = archetype.RestoreStamina > 0f;
            bool foodFull = food >= maxFood * 0.9f;
            if ((healsHp || healsMp || healsStam) &&
                foodFull &&
                (!healsHp || hp >= maxHp - 0.5f) &&
                (!healsMp || mana >= maxMana - 0.5f) &&
                (!healsStam || _locomotion.Stamina.Current >= maxSta - 0.5f))
            {
                _feedback.Notify(HudNotice.Info(GameText.Get("hud.vitals_full")));

                return false;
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

        if (hasArchetype && archetype is { ProjectileSpeed: > 0f, AttackManaCost: > 0f } &&
            mana < archetype.AttackManaCost)
        {
            _feedback.Notify(HudNotice.Warning(GameText.Get("hud.not_enough_mana")));

            return false;
        }

        ActionAnimationKind actionKind = ActionAnimationRules.ResolveActionKind(archetype);
        byte comboStep = _action.NextComboStep(actionKind);
        float actionDuration = ActionAnimationRules.ResolveActionDuration(actionKind, comboStep);
        _action.Action = new ActionState(
            actionKind,
            actionDuration,
            actionDuration,
            _action.AimDirection,
            activeSlot.ItemId,
            comboStep);

        if (actionKind is ActionAnimationKind.Punch or ActionAnimationKind.SwordSlash or ActionAnimationKind.AxeChop or ActionAnimationKind.PickaxeMine or ActionAnimationKind.BowShot or ActionAnimationKind.StaffCast)
        {
            _action.SwingTimer = actionDuration;
        }

        byte slot = _inventory.SelectedSlot;
        _ = _commands.SendAttackInputAsync(targetNetId, aimWorldPosition, slot);

        if (activeSlot.Quantity > 0 && hasArchetype && archetype is { Category: ItemCategory.Placeable or ItemCategory.Tool })
        {
            Vector2 playerPos = _avatar.Position;
            bool inReach = archetype.Category == ItemCategory.Placeable
                ? BuildingSession.IsPlacementInReach(playerPos, aimWorldPosition, _avatar.TileSize, _buildReachTiles())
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
    /// Returns whether a tool swing aimed at <paramref name="aimWorldPosition"/> reaches the aimed tile, measured as the
    /// server measures it (<see cref="ToolReach"/>: player centre to tile centre), so the client never predicts a strike
    /// the server refuses.
    /// </summary>
    public static bool IsToolStrikeInReach(Vector2 playerPos, Vector2 aimWorldPosition, float tileSize) =>
        ToolReach.IsWithin(playerPos, (int)MathF.Floor(aimWorldPosition.X / tileSize), (int)MathF.Floor(aimWorldPosition.Y / tileSize), tileSize);

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TryCastSkill(ushort skillId, Vector2 aimWorldPosition)
    {
        if (!this.CanSend ||
            _locomotion.IsAboardNow() ||
            _locomotion.IsRidingNow() ||
            !_skills.Current.TryGet(skillId, out SkillDefinition? skillDef) ||
            skillDef is null)
        {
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
            raceAllowed = SkillCatalog.CanRaceAccessSkill(skillDef, _local.RaceId, 1, _local.Class, _local.Traits, _local.Progression.UnlockedSkillMask);
            rank = _local.Progression.GetSkillRank(skillId);
            currentMana = _local.Mana;
            maxMana = _local.MaxMana;
            maxStamina = _local.MaxStamina;
            skillCd = _local.SkillCooldowns.GetValueOrDefault(skillId);
            actionLock = _local.SkillActionLockRemaining;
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
            _local.RecordPredictedCast(skillId, spec.CooldownSeconds, spec.CastLockSeconds, manaCost);
        }

        Vector2 pos = _avatar.Position;
        Vector2 delta = aimWorldPosition - pos;
        Vector2 aimDir = delta.LengthSquared() > 1e-4f ? Vector2.Normalize(delta) : _action.Facing;
        _action.AimDirection = aimDir;
        _action.Facing = aimDir;

        ActionAnimationKind actionKind = ActionAnimationRules.MapSkillAnimKind(skillDef.AnimArchetype);
        byte comboStep = _action.NextComboStep(actionKind);
        float duration = ActionAnimationRules.ResolveActionDuration(actionKind, comboStep);

        uint heldItemId;
        ulong targetNetId;
        lock (_world.Gate)
        {
            heldItemId = _inventory.Container.GetSlot(_inventory.SelectedSlot).ItemId;
            targetNetId = _remotes.LockedTargetNetworkId;
        }

        _action.Action = new ActionState(
            actionKind,
            duration,
            duration,
            aimDir,
            heldItemId,
            comboStep);
        if (actionKind == ActionAnimationKind.SpinSlash)
        {
            _action.SwingTimer = duration;
        }

        lock (_world.Gate)
        {
            SkillVfx.Emit(_feedback.Vfx, pos, aimWorldPosition, aimDir, skillDef, in spec, followEntityId: 0UL, followLocal: true);
        }

        byte abilityCode = AbilityInputEncoding.EncodeSkill(skillId);
        _ = _commands.SendAttackInputAsync(targetNetId, aimWorldPosition, abilityCode);
        return true;
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TryHarvestNearbyProp(out (int ChunkX, int ChunkY) modifiedChunk)
    {
        modifiedChunk = default;
        if (!this.CanSend || _locomotion.IsRidingNow())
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
                if (_world.ChunkWorld!.TryGetPropAt(wx, wy, out MapProp candidate) && !candidate.Destructibility.IsDestroyed)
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
            heldSlot = _inventory.Container.GetSlot(_inventory.SelectedSlot);
        }

        if (_locomotion.RefuseSwingWhileExhausted(_items.Rules.Items.TryGet(heldSlot.ItemId, out ItemArchetype? held) ? held : null))
        {
            return false;
        }

        Vector2 toProp = bestProp.WorldPosition - pos;
        Vector2 aimDir = toProp.LengthSquared() > 1e-4f ? Vector2.Normalize(toProp) : _action.Facing;
        _action.AimDirection = aimDir;
        _action.Facing = aimDir;

        ItemSlot activeSlot;
        lock (_world.Gate)
        {
            activeSlot = _inventory.Container.GetSlot(_inventory.SelectedSlot);
        }

        _ = _items.Rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? activeArchetype);
        ActionAnimationKind harvestKind = ActionAnimationRules.ResolveActionKind(activeArchetype);
        byte comboStep = _action.NextComboStep(harvestKind);
        float harvestDuration = ActionAnimationRules.ResolveActionDuration(harvestKind, comboStep);
        _action.SwingTimer = harvestDuration;
        _action.Action = new ActionState(
            harvestKind,
            harvestDuration,
            harvestDuration,
            aimDir,
            activeSlot.ItemId,
            comboStep);

        _ = _commands.SendPropHarvestAsync(bestWx, bestWy);
        modifiedChunk = (Chunk2D.ToChunkCoord(bestWx), Chunk2D.ToChunkCoord(bestWy));
        return true;
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TryPickupLoot(ulong lootNetworkId)
    {
        if (lootNetworkId == 0UL || !this.CanSend)
        {
            return false;
        }

        _ = _commands.SendPickupLootAsync(lootNetworkId);
        return true;
    }

    private bool IsActionLocked()
    {
        lock (_world.Gate)
        {
            return _local.SkillActionLockRemaining > 0.02f;
        }
    }
}
