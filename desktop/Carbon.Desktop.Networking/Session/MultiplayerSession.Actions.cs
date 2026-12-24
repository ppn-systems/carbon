// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Player;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Characters;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public void SelectHotbarSlot(byte slotIndex) => _inventory.SelectHotbarSlot(slotIndex);

    /// <inheritdoc/>
    public bool TryMoveInventorySlot(ushort fromSlot, ushort toSlot) => _inventory.TryMoveInventorySlot(fromSlot, toSlot);

    /// <inheritdoc/>
    public bool TryQuickMoveInventorySlot(ushort slotIndex) => _inventory.TryQuickMoveInventorySlot(slotIndex);

    /// <inheritdoc/>
    public bool TryDropInventoryItem(ushort slotIndex, int quantity) => _inventory.TryDropInventoryItem(slotIndex, quantity);

    /// <inheritdoc/>
    public bool TrySplitInventorySlot(ushort fromSlot, int quantity) => _inventory.TrySplitInventorySlot(fromSlot, quantity);

    /// <inheritdoc/>
    public bool TrySortInventory() => _inventory.TrySortInventory();

    /// <inheritdoc/>
    public bool TryDestroyInventoryItem(ushort slotIndex, int quantity) => _inventory.TryDestroyInventoryItem(slotIndex, quantity);

    /// <inheritdoc/>
    public bool TryCreativeSpawnItem(ushort itemId, ushort quantity, ushort targetSlot, Carbon.Contracts.Items.CreativeInventoryOp operation) => _inventory.TryCreativeSpawnItem(itemId, quantity, targetSlot, operation);

    /// <inheritdoc/>
    public bool TryCraftRecipe(ushort recipeId, ushort quantity = 1) => _inventory.TryCraftRecipe(recipeId, quantity);

    /// <inheritdoc/>
    public bool TryTriggerPrimaryAction(Vector2 aimWorldPosition, out (int ChunkX, int ChunkY) invalidatedChunk)
    {
        invalidatedChunk = default;
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true } || _locomotion.IsAboardNow() || _locomotion.IsRidingNow())
        {
            return false;
        }

        Vector2 pos = this.LocalPlayerInterpolatedPosition;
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
            hasArchetype = activeSlot.ItemId > 0 && _gameData.Items.Rules.Items.TryGet(activeSlot.ItemId, out archetype);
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

                if (!_gameData.Skills.Current.TryGet(archetype.UnlocksSkillId, out SkillDefinition? scrollSkill) ||
                    scrollSkill is null ||
                    !scrollSkill.IsAllowedForRace(this.LocalPlayerRaceId) ||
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
            Vector2 playerPos = this.LocalPlayerInterpolatedPosition;
            bool inReach = archetype.Category == ItemCategory.Placeable
                ? IsPlacementInReach(playerPos, aimWorldPosition, _avatar.TileSize, this.BuildReachTiles)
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
    internal static bool IsToolStrikeInReach(Vector2 playerPos, Vector2 aimWorldPosition, float tileSize) =>
        ToolReach.IsWithin(playerPos, (int)MathF.Floor(aimWorldPosition.X / tileSize), (int)MathF.Floor(aimWorldPosition.Y / tileSize), tileSize);

    /// <inheritdoc/>
    public bool TryCastSkill(ushort skillId, Vector2 aimWorldPosition)
    {
        if (!this.IsReady ||
            _connection.Tcp is not { IsConnected: true } ||
            _locomotion.IsAboardNow() ||
            _locomotion.IsRidingNow() ||
            !_gameData.Skills.Current.TryGet(skillId, out SkillDefinition? skillDef) ||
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
            raceAllowed = SkillCatalog.CanRaceAccessSkill(skillDef, this.LocalPlayerRaceId, 1, _local.Class, _local.Traits, _local.Progression.UnlockedSkillMask);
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

        Vector2 pos = this.LocalPlayerInterpolatedPosition;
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

    /// <inheritdoc/>
    public bool TrySetCreativeFlight(bool isFlying)
    {
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true })
        {
            return false;
        }

        lock (_world.Gate)
        {
            if ((_local.Traits & Carbon.Contracts.Common.CharacterTraits.CreativeMode) == 0)
            {
                return false;
            }

            _local.SetCreativeFlightOptimistic(isFlying);
            _locomotion.SyncCreativePhysicsLocked();
        }

        _ = _commands.SendCreativeFlightRequestAsync(isFlying);
        return true;
    }

    /// <inheritdoc/>
    public bool TryAllocateCharacterPoint(PointAllocationKind kind, ushort targetId, ushort amount = 1)
    {
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true } || amount == 0)
        {
            return false;
        }

        _ = _commands.SendAllocatePointAsync(kind, targetId, amount);
        return true;
    }

    /// <inheritdoc/>
    public bool TryRespecAttributes()
    {
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true })
        {
            return false;
        }

        ulong refundedPotential;
        lock (_world.Gate)
        {
            if (_local.Progression.GetTotalSpentAttributePoints() == 0)
            {
                _feedback.Notices.Add(HudNotice.Warning(GameText.Get("character.respec_nothing_to_reset")));
                return false;
            }

            bool isCreative = (_local.Traits & CharacterTraits.CreativeMode) != 0;
            if (!isCreative && !_inventory.HasRespecElixirLocked())
            {
                _feedback.Notices.Add(HudNotice.Warning(GameText.Get("character.respec_need_elixir")));
                return false;
            }

            refundedPotential = _gameData.Progression.Current?.ComputeTotalSpentPotential(_local.Progression) ?? 0UL;
            _feedback.Notices.Add(HudNotice.Info(GameText.Format(
                "character.respec_sent",
                new TextArg("tn", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatExact(refundedPotential)))));
        }

        _ = _commands.SendCharacterRespecAsync();
        return true;
    }

    /// <inheritdoc/>
    public bool TrySkillTraining(ulong npcNetworkId, ushort skillId, SkillTrainingOp operation)
    {
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true })
        {
            return false;
        }

        _ = _commands.SendSkillTrainingAsync(npcNetworkId, skillId, operation);
        return true;
    }

    /// <inheritdoc/>
    public bool TryEquipSkillSlot(byte slotIndex, ushort skillId)
    {
        if (!this.IsReady ||
            _connection.Tcp is not { IsConnected: true } ||
            slotIndex >= CharacterProgressionState.MaxEquippedSkillSlots)
        {
            return false;
        }

        lock (_world.Gate)
        {
            if (skillId != 0 && _local.Progression.GetSkillRank(skillId) == 0)
            {
                return false;
            }

            _local.Progression.SetEquippedSkill(slotIndex, skillId);
        }

        _ = _commands.SendEquipSkillAsync(slotIndex, skillId);
        return true;
    }

    /// <inheritdoc/>
    public bool TryToggleRest()
    {
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true })
        {
            return false;
        }

        bool rest = _local.RestMode == RestMode.None;
        _ = _commands.SendRestRequestAsync(rest);
        return true;
    }

    /// <inheritdoc/>
    public bool TryPickupLoot(ulong lootNetworkId)
    {
        if (lootNetworkId == 0UL || !this.IsReady || _connection.Tcp is not { IsConnected: true })
        {
            return false;
        }

        _ = _commands.SendPickupLootAsync(lootNetworkId);
        return true;
    }

    /// <inheritdoc/>
    public void DrainDirtyChunks(List<(int ChunkX, int ChunkY)> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_world.Gate)
        {
            for (int i = 0; i < _world.DirtyChunks.Count; i++)
            {
                destination.Add(_world.DirtyChunks[i]);
            }

            _world.DirtyChunks.Clear();
        }
    }

    /// <inheritdoc/>
    public bool TryHarvestNearbyProp(out (int ChunkX, int ChunkY) modifiedChunk)
    {
        modifiedChunk = default;
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true } || _locomotion.IsRidingNow())
        {
            return false;
        }

        Vector2 pos = this.LocalPlayerInterpolatedPosition;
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

        if (!found || this.SkillActionLockRemaining > 0.02f)
        {
            return false;
        }

        ItemSlot heldSlot;
        lock (_world.Gate)
        {
            heldSlot = _inventory.Container.GetSlot(_inventory.SelectedSlot);
        }

        if (_locomotion.RefuseSwingWhileExhausted(_gameData.Items.Rules.Items.TryGet(heldSlot.ItemId, out ItemArchetype? held) ? held : null))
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

        _ = _gameData.Items.Rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? activeArchetype);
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

    private void SendMoveInputAsync(Vector2 moveDir, bool sprint, bool jump = false) =>
        _ = _commands.SendMoveInputAsync(_clientTick, moveDir, sprint, jump);

    /// <summary>Requests boarding a world portal or Skyhaven airship/balloon dock (ADR-050).</summary>
    public Task RequestPortalInteractAsync(string targetWorldId, int portalTileX, int portalTileY) =>
        _commands.SendPortalInteractAsync(targetWorldId, portalTileX, portalTileY);
}
