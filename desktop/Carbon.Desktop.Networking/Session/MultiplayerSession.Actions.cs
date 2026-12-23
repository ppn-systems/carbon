// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps.C2S;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Replication;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using Carbon.Progression.Characters;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public void SelectHotbarSlot(byte slotIndex)
    {
        if (slotIndex >= 9)
        {
            return;
        }

        _selectedSlot = slotIndex;
        if (_connection.IsConnected)
        {
            _ = _commands.SendHotbarSlotAsync(slotIndex);
        }
    }

    /// <inheritdoc/>
    public bool TryTriggerPrimaryAction(Vector2 aimWorldPosition, out (int ChunkX, int ChunkY) invalidatedChunk)
    {
        invalidatedChunk = default;
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true } || this.IsAboardNow() || this.IsRidingNow())
        {
            return false;
        }

        Vector2 pos = this.LocalPlayerInterpolatedPosition;
        Vector2 delta = aimWorldPosition - pos;
        _lastAttackDir = delta.LengthSquared() > 1e-4f ? Vector2.Normalize(delta) : Vector2.UnitX;
        _localFacingDir = _lastAttackDir;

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
            activeSlot = _inventory.GetSlot(_selectedSlot);
            hasArchetype = activeSlot.ItemId > 0 && _items.Rules.Items.TryGet(activeSlot.ItemId, out archetype);
            if (!hasArchetype)
            {
                archetype = null;
            }

            targetNetId = _lockedTargetNetworkId;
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
                    lock (_world.Gate)
                    {
                        _hudNotifications.Add(HudNotice.Warning(GameText.Get("character.respec_nothing_to_reset")));
                    }

                    return false;
                }
            }

            if (archetype.UnlocksSkillId > 0)
            {
                if (skillUnlocked)
                {
                    lock (_world.Gate)
                    {
                        _hudNotifications.Add(HudNotice.Warning(GameText.Get("hud.skills.scroll_already_unlocked")));
                    }

                    return false;
                }

                if (!_skills.Current.TryGet(archetype.UnlocksSkillId, out SkillDefinition? scrollSkill) ||
                    scrollSkill is null ||
                    !scrollSkill.IsAllowedForRace(this.LocalPlayerRaceId) ||
                    playerLevel < scrollSkill.MinLevel)
                {
                    lock (_world.Gate)
                    {
                        _hudNotifications.Add(HudNotice.Warning(GameText.Format("hud.skills.req_level", new TextArg("level", scrollSkill?.MinLevel ?? 1))));
                    }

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
                (!healsStam || _stamina.Current >= maxSta - 0.5f))
            {
                lock (_world.Gate)
                {
                    _hudNotifications.Add(HudNotice.Info(GameText.Get("hud.vitals_full")));
                }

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
            this.RefuseSwingWhileExhausted(archetype))
        {
            return false;
        }

        if (hasArchetype && archetype is { ProjectileSpeed: > 0f, AttackManaCost: > 0f } &&
            mana < archetype.AttackManaCost)
        {
            lock (_world.Gate)
            {
                _hudNotifications.Add(HudNotice.Warning(GameText.Get("hud.not_enough_mana")));
            }

            return false;
        }

        ActionAnimationKind actionKind = ActionAnimationRules.ResolveActionKind(archetype);
        byte comboStep = _combo.Next(actionKind, _comboClock);
        float actionDuration = ActionAnimationRules.ResolveActionDuration(actionKind, comboStep);
        _currentAction = new ActionState(
            actionKind,
            actionDuration,
            actionDuration,
            _lastAttackDir,
            activeSlot.ItemId,
            comboStep);

        if (actionKind is ActionAnimationKind.Punch or ActionAnimationKind.SwordSlash or ActionAnimationKind.AxeChop or ActionAnimationKind.PickaxeMine or ActionAnimationKind.BowShot or ActionAnimationKind.StaffCast)
        {
            _attackSwingTimer = actionDuration;
        }

        byte slot = _selectedSlot;
        _ = _commands.SendAttackInputAsync(targetNetId, aimWorldPosition, slot);

        if (activeSlot.Quantity > 0 && hasArchetype && archetype is { Category: ItemCategory.Placeable or ItemCategory.Tool })
        {
            Vector2 playerPos = this.LocalPlayerInterpolatedPosition;
            bool inReach = archetype.Category == ItemCategory.Placeable
                ? IsPlacementInReach(playerPos, aimWorldPosition, _tileSize, this.BuildReachTiles)
                : IsToolStrikeInReach(playerPos, aimWorldPosition, _tileSize);
            if (inReach)
            {
                int aimTx = (int)MathF.Floor(aimWorldPosition.X / _tileSize);
                int aimTy = (int)MathF.Floor(aimWorldPosition.Y / _tileSize);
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

    /// <summary>
    /// Returns whether a placement aimed at <paramref name="aimWorldPosition"/> is within build reach, measured as the server
    /// measures it (<c>AuthoritativeWorld.IsWithinInteractRangeLocked</c>): player centre to the aimed tile's centre, at most
    /// <paramref name="reachTiles"/> tiles (<c>structures.json → placementReachTiles</c>).
    /// </summary>
    internal static bool IsPlacementInReach(Vector2 playerPos, Vector2 aimWorldPosition, float tileSize, float reachTiles)
    {
        Vector2 tileCentre = new(
            (MathF.Floor(aimWorldPosition.X / tileSize) + 0.5f) * tileSize,
            (MathF.Floor(aimWorldPosition.Y / tileSize) + 0.5f) * tileSize);
        float maxDist = reachTiles * tileSize;
        return Vector2.DistanceSquared(playerPos, tileCentre) <= maxDist * maxDist;
    }

    /// <inheritdoc/>
    public bool TryCastSkill(ushort skillId, Vector2 aimWorldPosition)
    {
        if (!this.IsReady ||
            _connection.Tcp is not { IsConnected: true } ||
            this.IsAboardNow() ||
            this.IsRidingNow() ||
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
            lock (_world.Gate)
            {
                _hudNotifications.Add(HudNotice.Warning(GameText.Get("hud.skill_locked")));
            }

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
            lock (_world.Gate)
            {
                _hudNotifications.Add(HudNotice.Warning(GameText.Get("hud.not_enough_mana")));
            }

            return false;
        }

        if (!this.TryPredictStaminaSpend(staminaCost))
        {
            return false;
        }

        lock (_world.Gate)
        {
            _local.RecordPredictedCast(skillId, spec.CooldownSeconds, spec.CastLockSeconds, manaCost);
        }

        Vector2 pos = this.LocalPlayerInterpolatedPosition;
        Vector2 delta = aimWorldPosition - pos;
        Vector2 aimDir = delta.LengthSquared() > 1e-4f ? Vector2.Normalize(delta) : _localFacingDir;
        _lastAttackDir = aimDir;
        _localFacingDir = aimDir;

        ActionAnimationKind actionKind = ActionAnimationRules.MapSkillAnimKind(skillDef.AnimArchetype);
        byte comboStep = _combo.Next(actionKind, _comboClock);
        float duration = ActionAnimationRules.ResolveActionDuration(actionKind, comboStep);

        uint heldItemId;
        ulong targetNetId;
        lock (_world.Gate)
        {
            heldItemId = _inventory.GetSlot(_selectedSlot).ItemId;
            targetNetId = _lockedTargetNetworkId;
        }

        _currentAction = new ActionState(
            actionKind,
            duration,
            duration,
            aimDir,
            heldItemId,
            comboStep);
        if (actionKind == ActionAnimationKind.SpinSlash)
        {
            _attackSwingTimer = duration;
        }

        lock (_world.Gate)
        {
            this.EmitSkillVfxLocked(pos, aimWorldPosition, aimDir, skillDef, in spec, followEntityId: 0UL, followLocal: true);
        }

        byte abilityCode = AbilityInputEncoding.EncodeSkill(skillId);
        _ = _commands.SendAttackInputAsync(targetNetId, aimWorldPosition, abilityCode);
        return true;
    }

    private void EmitSkillVfxLocked(
        Vector2 origin,
        Vector2 aimTarget,
        Vector2 aimDir,
        SkillDefinition skillDef,
        in SkillSpec spec,
        ulong followEntityId,
        bool followLocal)
    {
        if (spec.PrimaryVfx == VfxClipId.None)
        {
            return;
        }

        byte tier = spec.VisualTier;
        float tierScale = tier switch
        {
            >= 3 => 1.30f,
            2 => 1.05f,
            _ => 0.78f,
        };

        float rotation = skillDef.EffectKind is SkillEffectKind.ArcStrike or SkillEffectKind.ProjectileVolley or SkillEffectKind.DashStrike
            ? MathF.Atan2(aimDir.Y, aimDir.X)
            : 0f;
        if (skillDef.Id == SkillCatalog.WhirlwindId)
        {
            rotation = 0f;
        }

        Vector2 vfxPos = origin + new Vector2(0f, -8f);
        if (skillDef.EffectKind == SkillEffectKind.GroundNova)
        {
            float aimDist = Vector2.Distance(origin, aimTarget);
            float clamped = MathF.Min(aimDist, spec.CastRange > 0f ? spec.CastRange : 200f);
            vfxPos = origin + (aimDir * clamped);
        }
        else if (skillDef.EffectKind == SkillEffectKind.DashStrike)
        {
            float dash = spec.CastRange > 0f ? spec.CastRange : 72f;
            _vfxEvents.Add(new WorldVfxEvent(VfxClipId.WarpDashLarge, vfxPos, rotation, tierScale * 0.75f, DelaySeconds: 0f));
            vfxPos += aimDir * dash;
        }

        bool follow = skillDef.EffectKind is SkillEffectKind.SelfRestore or SkillEffectKind.SelfBuff;
        uint primaryTint = tier >= 3
            ? WorldVfxEvent.PackRgba(255, 248, 220, 255)
            : WorldVfxEvent.ColorWhite;

        _vfxEvents.Add(new WorldVfxEvent(
            spec.PrimaryVfx,
            vfxPos,
            rotation,
            tierScale,
            primaryTint,
            FollowEntityId: follow && !followLocal ? followEntityId : 0UL,
            FollowLocalPlayer: follow && followLocal));

        if (tier >= 2 && skillDef.EffectKind is SkillEffectKind.GroundNova or SkillEffectKind.ArcStrike && skillDef.Id != SkillCatalog.WhirlwindId)
        {
            _vfxEvents.Add(new WorldVfxEvent(
                VfxClipId.ChargeUpSmall,
                origin + new Vector2(0f, -8f),
                0f,
                tier >= 3 ? 1.1f : 0.85f,
                FollowEntityId: followLocal ? 0UL : followEntityId,
                FollowLocalPlayer: followLocal));
        }

        if (spec.AccentVfx != VfxClipId.None)
        {
            _vfxEvents.Add(new WorldVfxEvent(
                spec.AccentVfx,
                vfxPos,
                rotation,
                tierScale * 1.1f,
                DelaySeconds: 0.11f,
                FollowEntityId: follow && !followLocal ? followEntityId : 0UL,
                FollowLocalPlayer: follow && followLocal));
        }
    }

    /// <inheritdoc/>
    public bool TryMoveInventorySlot(ushort fromSlot, ushort toSlot)
    {
        if (!this.IsReady ||
            _connection.Tcp is not { IsConnected: true } ||
            fromSlot >= PlayerInventoryLayout.TotalCapacity ||
            toSlot >= PlayerInventoryLayout.TotalCapacity ||
            fromSlot == toSlot)
        {
            return false;
        }

        ushort expectedItemId;
        lock (_world.Gate)
        {
            ItemSlot src = _inventory.GetSlot(fromSlot);
            ItemSlot dst = _inventory.GetSlot(toSlot);
            if (src.IsEmpty ||
                !PlayerInventoryLayout.CanAcceptSlotItem(_items.Rules, toSlot, in src, ushort.MaxValue) ||
                !PlayerInventoryLayout.CanAcceptSlotItem(_items.Rules, fromSlot, in dst, ushort.MaxValue))
            {
                return false;
            }

            expectedItemId = (ushort)src.ItemId;
        }

        ushort seq = ++_itemSeqId;
        _ = _commands.SendMoveInventorySlotAsync(fromSlot, toSlot, expectedItemId, seq);
        return true;
    }

    /// <inheritdoc/>
    public bool TryQuickMoveInventorySlot(ushort slotIndex)
    {
        if (!this.IsReady ||
            _connection.Tcp is not { IsConnected: true } ||
            slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        int dest;
        lock (_world.Gate)
        {
            ItemSlot source = _inventory.GetSlot(slotIndex);
            if (source.IsEmpty)
            {
                return false;
            }

            dest = this.ResolveQuickMoveTargetSlot(slotIndex, in source);
        }

        return dest >= 0 && this.TryMoveInventorySlot(slotIndex, (ushort)dest);
    }

    /// <inheritdoc/>
    public bool TryUpgradeInventoryItem(ushort slotIndex, ushort protectionItemId = 0)
    {
        if (!this.IsReady ||
            _connection.Tcp is not { IsConnected: true } ||
            slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        // A local pre-check only avoids pointless requests; the server re-checks every cost and rolls the outcome.
        string? missing = null;
        lock (_world.Gate)
        {
            ItemRules rules = _items.Rules;
            ItemSlot target = _inventory.GetSlot(slotIndex);
            if (!ItemEnhancementPolicy.TryGetStep(rules, in target, out EnhancementStep? step))
            {
                return false;
            }

            ReadOnlySpan<RecipeIngredient> materials = step.MaterialSpan;
            for (int i = 0; i < materials.Length && missing is null; i++)
            {
                if (_inventory.CountItem(materials[i].ItemId) < materials[i].Quantity)
                {
                    missing = GameText.Get("forge.missing_materials");
                }
            }

            if (missing is null && _local.Gold < step.Gold)
            {
                missing = GameText.Get("forge.not_enough_gold");
            }

            if (missing is null && protectionItemId != 0 && _inventory.CountItem(protectionItemId) < 1)
            {
                missing = GameText.Get("forge.no_scroll");
            }

            if (missing is not null)
            {
                _hudNotifications.Add(HudNotice.Warning(missing));
            }
        }

        if (missing is not null)
        {
            return false;
        }

        ushort seq = ++_itemSeqId;
        _forge.SendUpgrade(slotIndex, protectionItemId, seq);
        return true;
    }

    /// <summary>Shows a server forge result on the HUD (notification, floating label); runs under the world lock.</summary>
    private void OnForgeResultLocked(OpStatus status, EnhancementOutcome outcome, ushort itemId, byte newLevel, bool protectionConsumed)
    {
        if (status != OpStatus.Ok)
        {
            _hudNotifications.Add(HudNotice.Warning(
                GameText.Get(status == OpStatus.RateLimited ? RequestRejections.TooFastKey
                : status == OpStatus.Conflict ? "forge.missing_costs"
                : status == OpStatus.OutOfRange ? "forge.out_of_range"
                : "forge.refused")));
            return;
        }

        string name = _items.GetDisplayName(itemId);
        (string note, string label) = outcome switch
        {
            EnhancementOutcome.Success => ("forge.note.success", "forge.label.success"),
            EnhancementOutcome.NoChange => (protectionConsumed ? "forge.note.no_change_guarded" : "forge.note.no_change", "forge.label.no_change"),
            EnhancementOutcome.Downgrade => ("forge.note.downgrade", "forge.label.downgrade"),
            EnhancementOutcome.Destroyed => ("forge.note.destroyed", "forge.label.destroyed"),
            EnhancementOutcome.None => (string.Empty, string.Empty),
            _ => (string.Empty, string.Empty),
        };

        if (note.Length == 0)
        {
            return;
        }

        TextArg itemArg = new("item", name);
        TextArg levelArg = new("level", newLevel);
        NoticeTone noteTone = outcome switch
        {
            EnhancementOutcome.Success => NoticeTone.Success,
            EnhancementOutcome.Downgrade => NoticeTone.Warning,
            EnhancementOutcome.Destroyed => NoticeTone.Error,
            EnhancementOutcome.NoChange or EnhancementOutcome.None => NoticeTone.Info,
            _ => NoticeTone.Info,
        };
        _hudNotifications.Add(new HudNotice(GameText.Format(note, itemArg, levelArg), noteTone));
        Vector2 pos = _world.Simulation is not null && _world.Simulation.Entities.IsAlive(_localPlayer)
            ? _world.Simulation.GetInterpolatedPosition(_localPlayer) + _visualOffset
            : Vector2.Zero;
        _combatEvents.Add(new CombatFeedbackEvent(
            pos + new Vector2(0f, -16f),
            0f,
            IsCritical: outcome != EnhancementOutcome.NoChange,
            IsHeal: outcome == EnhancementOutcome.Success,
            Label: GameText.Format(label, levelArg)));
    }

    /// <inheritdoc/>
    public bool TryDropInventoryItem(ushort slotIndex, int quantity)
    {
        if (!this.IsReady ||
            _connection.Tcp is not { IsConnected: true } ||
            slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        ushort expectedItemId;
        lock (_world.Gate)
        {
            ItemSlot slot = _inventory.GetSlot(slotIndex);
            if (slot.IsEmpty)
            {
                return false;
            }

            expectedItemId = (ushort)slot.ItemId;
        }

        ushort seq = ++_itemSeqId;
        _ = _commands.SendDropInventoryItemAsync(slotIndex, quantity, expectedItemId, seq);
        return true;
    }

    /// <inheritdoc/>
    public bool TrySplitInventorySlot(ushort fromSlot, int quantity)
    {
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true } || fromSlot >= PlayerInventoryLayout.BagLimit)
        {
            return false;
        }

        ushort expectedItemId;
        int target;
        lock (_world.Gate)
        {
            ItemSlot source = _inventory.GetSlot(fromSlot);
            if (source.IsEmpty || !source.IsStackable || quantity <= 0 || quantity >= source.Quantity)
            {
                return false;
            }

            Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            _inventory.Slots.CopyTo(slots);
            target = InventoryActionPolicy.FindSplitTargetSlot(slots, fromSlot);
            expectedItemId = (ushort)source.ItemId;
            if (target < 0)
            {
                _hudNotifications.Add(HudNotice.Warning(GameText.Get("inventory.split.no_space")));
                return false;
            }
        }

        ushort seq = ++_itemSeqId;
        _ = _commands.SendSplitInventorySlotAsync(fromSlot, (ushort)target, (ushort)quantity, expectedItemId, seq);
        return true;
    }

    /// <inheritdoc/>
    public bool TrySortInventory()
    {
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true })
        {
            return false;
        }

        ushort seq = ++_itemSeqId;
        _ = _commands.SendSortInventoryAsync(seq);
        return true;
    }

    /// <inheritdoc/>
    public bool TryDestroyInventoryItem(ushort slotIndex, int quantity)
    {
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true } || slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        ushort expectedItemId;
        lock (_world.Gate)
        {
            ItemSlot slot = _inventory.GetSlot(slotIndex);
            if (slot.IsEmpty)
            {
                return false;
            }

            expectedItemId = (ushort)slot.ItemId;
        }

        ushort seq = ++_itemSeqId;
        _ = _commands.SendDestroyInventoryItemAsync(slotIndex, quantity, expectedItemId, seq);
        return true;
    }

    /// <inheritdoc/>
    public bool TryCreativeSpawnItem(
        ushort itemId,
        ushort quantity,
        ushort targetSlot,
        Carbon.Contracts.Items.CreativeInventoryOp operation)
    {
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true })
        {
            return false;
        }

        if ((_local.Traits & Carbon.Contracts.Common.CharacterTraits.CreativeMode) == 0)
        {
            return false;
        }

        _ = _commands.SendCreativeSpawnItemAsync(itemId, quantity, targetSlot, operation);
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
            this.SyncLocalPlayerCreativePhysicsLocked();
        }

        _ = _commands.SendCreativeFlightRequestAsync(isFlying);
        return true;
    }

    /// <inheritdoc/>
    public void SetLockedTarget(ulong networkId)
    {
        lock (_world.Gate)
        {
            if (networkId == 0UL || !_world.RemoteEntities.TryGetValue(networkId, out RemoteEntityState? target) || target.CurrentHealth <= 0f)
            {
                _lockedTargetNetworkId = 0UL;
                return;
            }

            _lockedTargetNetworkId = networkId;
        }
    }

    /// <inheritdoc/>
    public bool CycleNearestHostileTarget(float maxRange = 340f)
    {
        if (!this.IsReady)
        {
            return false;
        }

        Vector2 pos = this.LocalPlayerInterpolatedPosition;
        float maxDistSq = maxRange * maxRange;
        List<(ulong NetworkId, float DistSq)> candidates = [];

        lock (_world.Gate)
        {
            foreach (KeyValuePair<ulong, RemoteEntityState> kvp in _world.RemoteEntities)
            {
                RemoteEntityState rs = kvp.Value;
                if (rs.Kind != EntityKind.Monster || rs.CurrentHealth <= 0f)
                {
                    continue;
                }

                float d2 = Vector2.DistanceSquared(pos, rs.Position);
                if (d2 <= maxDistSq)
                {
                    candidates.Add((rs.NetworkId, d2));
                }
            }

            if (candidates.Count == 0)
            {
                _lockedTargetNetworkId = 0UL;
                return false;
            }

            candidates.Sort(static (a, b) => a.DistSq.CompareTo(b.DistSq));
            int nextIndex = 0;
            if (_lockedTargetNetworkId != 0UL)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (candidates[i].NetworkId == _lockedTargetNetworkId)
                    {
                        nextIndex = (i + 1) % candidates.Count;
                        break;
                    }
                }
            }

            _lockedTargetNetworkId = candidates[nextIndex].NetworkId;
            return true;
        }
    }

    /// <inheritdoc/>
    public bool TryDemolishStructure(Vector2 aimWorldPosition, out (int ChunkX, int ChunkY) modifiedChunk)
    {
        modifiedChunk = default;
        if (!this.IsReady || _world.ChunkWorld is null)
        {
            return false;
        }

        int tx = (int)MathF.Floor(aimWorldPosition.X / _tileSize);
        int ty = (int)MathF.Floor(aimWorldPosition.Y / _tileSize);
        bool hasStructure = _world.ChunkWorld.Buildings.TryGetStructure(tx, ty, out StructureTile existing) &&
            existing.Type != StructureKind.None;

        // A blueprint / frame (synced through chunk deltas) is cancelled by the same request.
        if (!hasStructure && !_world.ChunkWorld.Construction.IsReserved(tx, ty))
        {
            return false;
        }

        modifiedChunk = (Chunk2D.ToChunkCoord(tx), Chunk2D.ToChunkCoord(ty));
        if (_connection.IsConnected)
        {
            _ = _commands.SendStructureDemolishAsync(tx, ty);
            return true;
        }

        lock (_world.Gate)
        {
            if (_world.ChunkWorld.Buildings.TryDemolishStructure(tx, ty))
            {
                _world.DirtyChunks.Add(modifiedChunk);
                return true;
            }
        }

        return false;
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
                _hudNotifications.Add(HudNotice.Warning(GameText.Get("character.respec_nothing_to_reset")));
                return false;
            }

            bool isCreative = (_local.Traits & CharacterTraits.CreativeMode) != 0;
            if (!isCreative && !this.HasBackpackRespecElixirLocked())
            {
                _hudNotifications.Add(HudNotice.Warning(GameText.Get("character.respec_need_elixir")));
                return false;
            }

            refundedPotential = _progression.Current?.ComputeTotalSpentPotential(_local.Progression) ?? 0UL;
            _hudNotifications.Add(HudNotice.Info(GameText.Format(
                "character.respec_sent",
                new TextArg("tn", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatExact(refundedPotential)))));
        }

        _ = _commands.SendCharacterRespecAsync();
        return true;
    }

    private bool HasBackpackRespecElixirLocked()
    {
        int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, _inventory.Capacity);
        for (int i = 0; i < bagLimit; i++)
        {
            ItemSlot slot = _inventory.GetSlot(i);
            if (!slot.IsEmpty &&
                slot.Quantity > 0 &&
                _items.Rules.Items.TryGet(slot.ItemId, out ItemArchetype? def) &&
                def is { ResetsAttributes: true })
            {
                return true;
            }
        }

        return false;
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

    private int ResolveQuickMoveTargetSlot(ushort slotIndex, in ItemSlot source)
    {
        if (slotIndex < PlayerInventoryLayout.BagLimit &&
            _items.Rules.Items.TryGet(source.ItemId, out ItemArchetype? def))
        {
            int armorSlot = PlayerInventoryLayout.GetArmorSlotIndex(def.EquipSlot);
            if (armorSlot >= 0 && armorSlot < _inventory.Capacity)
            {
                return armorSlot;
            }
        }

        if (slotIndex >= PlayerInventoryLayout.BagLimit)
        {
            int bagSlot = this.FindOpenOrMergeSlot(in source, PlayerInventoryLayout.BackpackStart, Math.Min(PlayerInventoryLayout.BagLimit, _inventory.Capacity));
            if (bagSlot < 0)
            {
                bagSlot = this.FindOpenOrMergeSlot(in source, 0, Math.Min(PlayerInventoryLayout.HotbarCount, _inventory.Capacity));
            }

            return bagSlot;
        }

        int start = slotIndex < PlayerInventoryLayout.HotbarCount ? PlayerInventoryLayout.BackpackStart : 0;
        int end = slotIndex < PlayerInventoryLayout.HotbarCount
            ? Math.Min(PlayerInventoryLayout.BagLimit, _inventory.Capacity)
            : Math.Min(PlayerInventoryLayout.HotbarCount, _inventory.Capacity);
        return this.FindOpenOrMergeSlot(in source, start, end);
    }

    private int FindOpenOrMergeSlot(in ItemSlot source, int startInclusive, int endExclusive)
    {
        if (source.IsStackable)
        {
            int maxStack = _items.GetMaxStackSize(source.ItemId);
            for (int i = startInclusive; i < endExclusive; i++)
            {
                ItemSlot candidate = _inventory.GetSlot(i);
                if (candidate.ItemId == source.ItemId && candidate.IsStackable && candidate.Quantity < maxStack)
                {
                    return i;
                }
            }
        }

        for (int i = startInclusive; i < endExclusive; i++)
        {
            if (_inventory.GetSlot(i).IsEmpty)
            {
                return i;
            }
        }

        return -1;
    }

    /// <inheritdoc/>
    public bool TryCraftRecipe(ushort recipeId, ushort quantity = 1)
    {
        if (!this.IsReady ||
            _connection.Tcp is not { IsConnected: true } ||
            quantity == 0 ||
            quantity > 64 ||
            !_items.Rules.Recipes.TryGet(recipeId, out CraftingRecipe? recipe))
        {
            return false;
        }

        lock (_world.Gate)
        {
            int bagCap = Math.Min(PlayerInventoryLayout.BagLimit, _inventory.Capacity);
            for (int rIdx = 0; rIdx < recipe.Ingredients.Count; rIdx++)
            {
                RecipeIngredient ing = recipe.Ingredients[rIdx];
                int needed = ing.Quantity * quantity;
                int avail = 0;
                for (int s = 0; s < bagCap; s++)
                {
                    ItemSlot cur = _inventory.GetSlot(s);
                    if (cur.ItemId == ing.ItemId && cur.Quantity > 0 && cur.UpgradeLevel == 0)
                    {
                        avail += cur.Quantity;
                    }
                }

                if (avail < needed)
                {
                    return false;
                }
            }
        }

        _ = _commands.SendCraftItemAsync(recipeId, quantity);
        return true;
    }

    /// <inheritdoc/>
    public void DrainCombatEvents(List<CombatFeedbackEvent> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_world.Gate)
        {
            for (int i = 0; i < _combatEvents.Count; i++)
            {
                destination.Add(_combatEvents[i]);
            }

            _combatEvents.Clear();
        }
    }

    /// <inheritdoc/>
    public void DrainVfxEvents(List<WorldVfxEvent> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_world.Gate)
        {
            for (int i = 0; i < _vfxEvents.Count; i++)
            {
                destination.Add(_vfxEvents[i]);
            }

            _vfxEvents.Clear();
        }
    }

    /// <inheritdoc/>
    public void DrainItemBreakEvents(List<ItemBreakEvent> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_world.Gate)
        {
            for (int i = 0; i < _itemBreakEvents.Count; i++)
            {
                destination.Add(_itemBreakEvents[i]);
            }

            _itemBreakEvents.Clear();
        }
    }

    /// <inheritdoc/>
    public void DrainStrikeImpactEvents(List<StrikeImpactEvent> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_world.Gate)
        {
            for (int i = 0; i < _strikeImpactEvents.Count; i++)
            {
                destination.Add(_strikeImpactEvents[i]);
            }

            _strikeImpactEvents.Clear();
        }
    }

    /// <inheritdoc/>
    public void DrainPropImpactEvents(List<PropImpactEvent> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_world.Gate)
        {
            for (int i = 0; i < _propImpactEvents.Count; i++)
            {
                destination.Add(_propImpactEvents[i]);
            }

            _propImpactEvents.Clear();
        }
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
    public void DrainHudNotifications(List<HudNotice> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_world.Gate)
        {
            for (int i = 0; i < _hudNotifications.Count; i++)
            {
                destination.Add(_hudNotifications[i]);
            }

            _hudNotifications.Clear();
        }
    }

    /// <inheritdoc/>
    public bool TryHarvestNearbyProp(out (int ChunkX, int ChunkY) modifiedChunk)
    {
        modifiedChunk = default;
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true } || this.IsRidingNow())
        {
            return false;
        }

        Vector2 pos = this.LocalPlayerInterpolatedPosition;
        int ptx = (int)MathF.Floor(pos.X / _tileSize);
        int pty = (int)MathF.Floor(pos.Y / _tileSize);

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
            heldSlot = _inventory.GetSlot(_selectedSlot);
        }

        if (this.RefuseSwingWhileExhausted(_items.Rules.Items.TryGet(heldSlot.ItemId, out ItemArchetype? held) ? held : null))
        {
            return false;
        }

        Vector2 toProp = bestProp.WorldPosition - pos;
        Vector2 aimDir = toProp.LengthSquared() > 1e-4f ? Vector2.Normalize(toProp) : _localFacingDir;
        _lastAttackDir = aimDir;
        _localFacingDir = aimDir;

        ItemSlot activeSlot;
        lock (_world.Gate)
        {
            activeSlot = _inventory.GetSlot(_selectedSlot);
        }

        _ = _items.Rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? activeArchetype);
        ActionAnimationKind harvestKind = ActionAnimationRules.ResolveActionKind(activeArchetype);
        byte comboStep = _combo.Next(harvestKind, _comboClock);
        float harvestDuration = ActionAnimationRules.ResolveActionDuration(harvestKind, comboStep);
        _attackSwingTimer = harvestDuration;
        _currentAction = new ActionState(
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

    /// <inheritdoc/>
    public bool TryPlaceStructure(int tileX, int tileY, StructureKind structureType, StructureRotation rotation = StructureRotation.North)
    {
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true } || structureType == StructureKind.None)
        {
            return false;
        }

        if (_structures.Current is not { } catalog || !catalog.TryGet(structureType, out StructureDefinition def))
        {
            return false;
        }

        lock (_world.Gate)
        {
            if (!_items.Rules.HasBuildToolForTier(_inventory.Slots, def.ToolTier))
            {
                return false;
            }
        }

        if (this.IsRefusedByWorldBoss([(tileX, tileY)]))
        {
            return false;
        }

        _ = _commands.SendStructurePlaceAsync(tileX, tileY, structureType, rotation);
        return true;
    }

    /// <inheritdoc/>
    public bool TryPlaceStructureBatch(ReadOnlySpan<(int X, int Y)> tiles, StructureKind structureType, StructureRotation rotation = StructureRotation.North)
    {
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true } || structureType == StructureKind.None ||
            tiles.IsEmpty || tiles.Length > MapStructurePlaceBatch.MaxTiles)
        {
            return false;
        }

        if (_structures.Current is not { } catalog || !catalog.TryGet(structureType, out StructureDefinition def))
        {
            return false;
        }

        lock (_world.Gate)
        {
            if (!_items.Rules.HasBuildToolForTier(_inventory.Slots, def.ToolTier))
            {
                return false;
            }
        }

        if (this.IsRefusedByWorldBoss(tiles))
        {
            return false;
        }

        int[] xs = new int[tiles.Length];
        int[] ys = new int[tiles.Length];
        for (int i = 0; i < tiles.Length; i++)
        {
            xs[i] = tiles[i].X;
            ys[i] = tiles[i].Y;
        }

        _ = _commands.SendStructurePlaceBatchAsync(xs, ys, structureType, rotation);
        return true;
    }

    /// <inheritdoc/>
    public bool TryToggleDoor(int tileX, int tileY)
    {
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true } ||
            !_world.ChunkWorld!.Buildings.TryGetStructure(tileX, tileY, out StructureTile st) || st.Category != StructureCategory.Door)
        {
            return false;
        }

        _ = _commands.SendDoorToggleAsync(tileX, tileY);
        return true;
    }

    /// <inheritdoc/>
    public bool TryRepairStructure(int tileX, int tileY)
    {
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true } || _world.ChunkWorld is null ||
            !_world.ChunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile st) || !st.IsOccupied)
        {
            return false;
        }

        _ = _commands.SendStructureRepairAsync(tileX, tileY);
        return true;
    }

    /// <inheritdoc/>
    public bool TryUninstallStructure(int tileX, int tileY)
    {
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true } || _world.ChunkWorld is null ||
            !_world.ChunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile st) || !st.IsOccupied)
        {
            return false;
        }

        _ = _commands.SendStructureUninstallAsync(tileX, tileY);
        return true;
    }

    /// <inheritdoc/>
    public bool TryToggleNoRoof(int tileX, int tileY, bool noRoof)
    {
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true } || _world.ChunkWorld is null)
        {
            return false;
        }

        _ = _commands.SendRoofToggleAsync(tileX, tileY, noRoof);
        return true;
    }

    /// <inheritdoc/>
    public bool TryUpdateBuildPermission(string targetCharacterName, bool allow)
    {
        if (!this.IsReady || _connection.Tcp is not { IsConnected: true } || string.IsNullOrWhiteSpace(targetCharacterName))
        {
            return false;
        }

        _ = _commands.SendBuildPermissionUpdateAsync(targetCharacterName, allow);
        return true;
    }

    private void SendMoveInputAsync(Vector2 moveDir, bool sprint, bool jump = false) =>
        _ = _commands.SendMoveInputAsync(_clientTick, moveDir, sprint, jump);

    /// <summary>Requests boarding a world portal or Skyhaven airship/balloon dock (ADR-050).</summary>
    public Task RequestPortalInteractAsync(string targetWorldId, int portalTileX, int portalTileY) =>
        _commands.SendPortalInteractAsync(targetWorldId, portalTileX, portalTileY);
}
