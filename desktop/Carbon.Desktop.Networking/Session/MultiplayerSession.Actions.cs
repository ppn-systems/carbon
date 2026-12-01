// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.C2S;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Contracts.Maps.C2S;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Replication;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using Carbon.Items.Progression;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;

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
        if (_tcpSession is { IsConnected: true })
        {
            _ = this.DispatchHotbarSlotAsync(slotIndex);
        }
    }

    /// <inheritdoc/>
    public bool TryTriggerPrimaryAction(Vector2 aimWorldPosition, out (int ChunkX, int ChunkY) invalidatedChunk)
    {
        invalidatedChunk = default;
        if (!this.IsReady || _tcpSession is not { IsConnected: true })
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
        lock (_worldGate)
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
            playerLevel = _local.Level;
            food = _local.Food;
            maxFood = _local.MaxFood;
            hp = _local.Health;
            maxHp = _local.MaxHealth;
            mana = _local.Mana;
            maxMana = _local.MaxMana;
            maxSta = _local.MaxStamina;
        }

        _ = skillRank;
        if (hasArchetype && archetype is { Category: ItemCategory.Consumable })
        {
            if (archetype.UnlocksSkillId > 0)
            {
                if (skillUnlocked)
                {
                    lock (_worldGate)
                    {
                        _hudNotifications.Add(GameText.Get("hud.skills.scroll_already_unlocked"));
                    }

                    return false;
                }

                if (!SkillCatalog.Skills.TryGet(archetype.UnlocksSkillId, out SkillDefinition? scrollSkill) ||
                    scrollSkill is null ||
                    !scrollSkill.IsAllowedForRace(this.LocalPlayerRaceId) ||
                    playerLevel < scrollSkill.MinLevel)
                {
                    lock (_worldGate)
                    {
                        _hudNotifications.Add(GameText.Format("hud.skills.req_level", new TextArg("level", scrollSkill?.MinLevel ?? 1)));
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
                lock (_worldGate)
                {
                    _hudNotifications.Add(GameText.Get("hud.vitals_full"));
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
            lock (_worldGate)
            {
                _hudNotifications.Add(GameText.Get("hud.not_enough_mana"));
            }

            return false;
        }

        ActionAnimationKind actionKind = ResolveActionKind(archetype);
        byte comboStep = _combo.Next(actionKind, _comboClock);
        float actionDuration = ResolveActionDuration(actionKind, comboStep);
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
        _ = this.DispatchAttackInputAsync(targetNetId, aimWorldPosition, slot);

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
            _tcpSession is not { IsConnected: true } ||
            !SkillCatalog.Skills.TryGet(skillId, out SkillDefinition? skillDef))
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
        lock (_worldGate)
        {
            raceAllowed = SkillCatalog.CanRaceAccessSkill(skillDef, this.LocalPlayerRaceId, _local.Level, _local.Class, _local.Traits, _local.Progression.UnlockedSkillMask);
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
            lock (_worldGate)
            {
                _hudNotifications.Add(GameText.Get("hud.skill_locked"));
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
            lock (_worldGate)
            {
                _hudNotifications.Add(GameText.Get("hud.not_enough_mana"));
            }

            return false;
        }

        if (!this.TryPredictStaminaSpend(staminaCost))
        {
            return false;
        }

        lock (_worldGate)
        {
            _local.RecordPredictedCast(skillId, spec.CooldownSeconds, spec.CastLockSeconds, manaCost);
        }

        Vector2 pos = this.LocalPlayerInterpolatedPosition;
        Vector2 delta = aimWorldPosition - pos;
        Vector2 aimDir = delta.LengthSquared() > 1e-4f ? Vector2.Normalize(delta) : _localFacingDir;
        _lastAttackDir = aimDir;
        _localFacingDir = aimDir;

        ActionAnimationKind actionKind = MapSkillAnimKind(skillDef.AnimArchetype);
        byte comboStep = _combo.Next(actionKind, _comboClock);
        float duration = ResolveActionDuration(actionKind, comboStep);

        uint heldItemId;
        ulong targetNetId;
        lock (_worldGate)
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

        lock (_worldGate)
        {
            this.EmitSkillVfxLocked(pos, aimWorldPosition, aimDir, skillDef, in spec, followEntityId: 0UL, followLocal: true);
        }

        byte abilityCode = AbilityInputEncoding.EncodeSkill(skillId);
        _ = this.DispatchAttackInputAsync(targetNetId, aimWorldPosition, abilityCode);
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
            _tcpSession is not { IsConnected: true } ||
            fromSlot >= PlayerInventoryLayout.TotalCapacity ||
            toSlot >= PlayerInventoryLayout.TotalCapacity ||
            fromSlot == toSlot)
        {
            return false;
        }

        ushort expectedItemId;
        lock (_worldGate)
        {
            ItemSlot src = _inventory.GetSlot(fromSlot);
            ItemSlot dst = _inventory.GetSlot(toSlot);
            if (src.IsEmpty ||
                !PlayerInventoryLayout.CanAcceptSlotItem(_items.Rules, toSlot, in src, _local.Level) ||
                !PlayerInventoryLayout.CanAcceptSlotItem(_items.Rules, fromSlot, in dst, _local.Level))
            {
                return false;
            }

            expectedItemId = (ushort)src.ItemId;
        }

        ushort seq = ++_itemSeqId;
        _ = this.DispatchMoveInventorySlotAsync(fromSlot, toSlot, expectedItemId, seq);
        return true;
    }

    /// <inheritdoc/>
    public bool TryQuickMoveInventorySlot(ushort slotIndex)
    {
        if (!this.IsReady ||
            _tcpSession is not { IsConnected: true } ||
            slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        int dest;
        lock (_worldGate)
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
            _tcpSession is not { IsConnected: true } ||
            slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        // A local pre-check only avoids pointless requests; the server re-checks every cost and rolls the outcome.
        string? missing = null;
        lock (_worldGate)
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

            if (missing is null && _local.Gold < ItemEnhancementPolicy.GetGoldFee(rules, in target, step))
            {
                missing = GameText.Get("forge.not_enough_gold");
            }

            if (missing is null && protectionItemId != 0 && _inventory.CountItem(protectionItemId) < 1)
            {
                missing = GameText.Get("forge.no_scroll");
            }

            if (missing is not null)
            {
                _hudNotifications.Add(missing);
            }
        }

        if (missing is not null)
        {
            return false;
        }

        ushort seq = ++_itemSeqId;
        _ = this.ExecuteUpgradeRequestAsync(slotIndex, protectionItemId, seq);
        return true;
    }

    private async Task ExecuteUpgradeRequestAsync(ushort slotIndex, ushort protectionItemId, ushort seq)
    {
        TcpSession? tcp = _tcpSession;
        if (tcp is null || !tcp.IsConnected)
        {
            return;
        }

        try
        {
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(4000).WithEncrypt(tcp.State.EncryptionEnabled);
            using PacketScope<UpgradeInventoryItem> lease = PacketFactory<UpgradeInventoryItem>.Acquire();
            lease.Value.SlotIndex = slotIndex;
            lease.Value.ProtectionItemId = protectionItemId;
            lease.Value.SequenceId = seq;

            using EnhancementResult reply = await tcp.RequestAsync<EnhancementResult>(
                lease.Value,
                reqOpts,
                predicate: null,
                CancellationToken.None).ConfigureAwait(false);
            this.ApplyForgeResult(reply.Status, reply.Outcome, reply.ItemId, reply.NewLevel, reply.ProtectionConsumed);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Transient transport error ignored cleanly.
        }
    }

    /// <summary>Records a server forge result for the HUD (feedback pulse, outcome effect, notification).</summary>
    private void ApplyForgeResult(OpStatus status, EnhancementOutcome outcome, ushort itemId, byte newLevel, bool protectionConsumed)
    {
        lock (_worldGate)
        {
            if (status != OpStatus.Ok)
            {
                _hudNotifications.Add(
                    GameText.Get(status == OpStatus.Conflict ? "forge.missing_costs"
                    : status == OpStatus.OutOfRange ? "forge.out_of_range"
                    : "forge.refused"));
                return;
            }

            _forgeFeedbackTimer = 1.25f;
            _lastForgeSucceeded = outcome == EnhancementOutcome.Success;
            _lastForgeOutcome = outcome;
            _lastForgeNewLevel = newLevel;
            _ = Interlocked.Increment(ref _forgeResultSerial);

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
            _hudNotifications.Add(GameText.Format(note, itemArg, levelArg));
            Vector2 pos = _simulation is not null && _simulation.Entities.IsAlive(_localPlayer)
                ? _simulation.GetInterpolatedPosition(_localPlayer) + _visualOffset
                : Vector2.Zero;
            _combatEvents.Add(new CombatFeedbackEvent(
                pos + new Vector2(0f, -16f),
                0f,
                IsCritical: outcome != EnhancementOutcome.NoChange,
                IsHeal: outcome == EnhancementOutcome.Success,
                Label: GameText.Format(label, levelArg)));
        }
    }

    /// <inheritdoc/>
    public bool TryDropInventoryItem(ushort slotIndex, int quantity)
    {
        if (!this.IsReady ||
            _tcpSession is not { IsConnected: true } ||
            slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        ushort expectedItemId;
        lock (_worldGate)
        {
            ItemSlot slot = _inventory.GetSlot(slotIndex);
            if (slot.IsEmpty)
            {
                return false;
            }

            expectedItemId = (ushort)slot.ItemId;
        }

        ushort seq = ++_itemSeqId;
        _ = this.DispatchDropInventoryItemAsync(slotIndex, quantity, expectedItemId, seq);
        return true;
    }

    /// <inheritdoc/>
    public bool TrySplitInventorySlot(ushort fromSlot, int quantity)
    {
        if (!this.IsReady || _tcpSession is not { IsConnected: true } || fromSlot >= PlayerInventoryLayout.BagLimit)
        {
            return false;
        }

        ushort expectedItemId;
        int target;
        lock (_worldGate)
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
                _hudNotifications.Add(GameText.Get("inventory.split.no_space"));
                return false;
            }
        }

        ushort seq = ++_itemSeqId;
        _ = this.DispatchSplitInventorySlotAsync(fromSlot, (ushort)target, (ushort)quantity, expectedItemId, seq);
        return true;
    }

    /// <inheritdoc/>
    public bool TrySortInventory()
    {
        if (!this.IsReady || _tcpSession is not { IsConnected: true })
        {
            return false;
        }

        ushort seq = ++_itemSeqId;
        _ = this.DispatchSortInventoryAsync(seq);
        return true;
    }

    /// <inheritdoc/>
    public bool TryDestroyInventoryItem(ushort slotIndex, int quantity)
    {
        if (!this.IsReady || _tcpSession is not { IsConnected: true } || slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        ushort expectedItemId;
        lock (_worldGate)
        {
            ItemSlot slot = _inventory.GetSlot(slotIndex);
            if (slot.IsEmpty)
            {
                return false;
            }

            expectedItemId = (ushort)slot.ItemId;
        }

        ushort seq = ++_itemSeqId;
        _ = this.DispatchDestroyInventoryItemAsync(slotIndex, quantity, expectedItemId, seq);
        return true;
    }

    /// <inheritdoc/>
    public void SetLockedTarget(ulong networkId)
    {
        lock (_worldGate)
        {
            if (networkId == 0UL || !_remoteEntities.TryGetValue(networkId, out RemoteEntityState? target) || target.CurrentHealth <= 0f)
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

        lock (_worldGate)
        {
            foreach (KeyValuePair<ulong, RemoteEntityState> kvp in _remoteEntities)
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
        if (!this.IsReady || _chunkWorld is null)
        {
            return false;
        }

        int tx = (int)MathF.Floor(aimWorldPosition.X / _tileSize);
        int ty = (int)MathF.Floor(aimWorldPosition.Y / _tileSize);
        bool hasStructure = _chunkWorld.Buildings.TryGetStructure(tx, ty, out StructureTile existing) &&
            existing.Type != StructureType.None;

        // A blueprint / frame (synced through chunk deltas) is cancelled by the same request.
        if (!hasStructure && !_chunkWorld.Construction.IsReserved(tx, ty))
        {
            return false;
        }

        modifiedChunk = (Chunk2D.ToChunkCoord(tx), Chunk2D.ToChunkCoord(ty));
        if (_tcpSession is { IsConnected: true })
        {
            _ = this.DispatchStructureDemolishAsync(tx, ty);
            return true;
        }

        lock (_worldGate)
        {
            if (_chunkWorld.Buildings.TryDemolishStructure(tx, ty))
            {
                _dirtyChunks.Add(modifiedChunk);
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public bool TryAllocateCharacterPoint(PointAllocationKind kind, ushort targetId, byte amount = 1)
    {
        if (!this.IsReady || _tcpSession is not { IsConnected: true } || amount == 0)
        {
            return false;
        }

        _ = this.DispatchAllocatePointAsync(kind, targetId, amount);
        return true;
    }

    /// <inheritdoc/>
    public bool TryEquipSkillSlot(byte slotIndex, ushort skillId)
    {
        if (!this.IsReady ||
            _tcpSession is not { IsConnected: true } ||
            slotIndex >= CharacterProgressionState.MaxEquippedSkillSlots)
        {
            return false;
        }

        lock (_worldGate)
        {
            if (skillId != 0 && _local.Progression.GetSkillRank(skillId) == 0)
            {
                return false;
            }

            _local.Progression.SetEquippedSkill(slotIndex, skillId);
        }

        _ = this.DispatchEquipSkillAsync(slotIndex, skillId);
        return true;
    }

    /// <inheritdoc/>
    public bool TryToggleRest()
    {
        if (!this.IsReady || _tcpSession is not { IsConnected: true })
        {
            return false;
        }

        bool rest = _local.RestMode == RestMode.None;
        _ = this.DispatchRestRequestAsync(rest);
        return true;
    }

    /// <inheritdoc/>
    public bool TryPickupLoot(ulong lootNetworkId)
    {
        if (lootNetworkId == 0UL || !this.IsReady || _tcpSession is not { IsConnected: true })
        {
            return false;
        }

        _ = this.DispatchPickupLootAsync(lootNetworkId);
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
            _tcpSession is not { IsConnected: true } ||
            quantity == 0 ||
            quantity > 64 ||
            !_items.Rules.Recipes.TryGet(recipeId, out CraftingRecipe? recipe))
        {
            return false;
        }

        lock (_worldGate)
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

        _ = this.DispatchCraftItemAsync(recipeId, quantity);
        return true;
    }

    /// <inheritdoc/>
    public void DrainCombatEvents(List<CombatFeedbackEvent> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_worldGate)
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
        lock (_worldGate)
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
        lock (_worldGate)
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
        lock (_worldGate)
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
        lock (_worldGate)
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
        lock (_worldGate)
        {
            for (int i = 0; i < _dirtyChunks.Count; i++)
            {
                destination.Add(_dirtyChunks[i]);
            }

            _dirtyChunks.Clear();
        }
    }

    /// <inheritdoc/>
    public void DrainHudNotifications(List<string> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_worldGate)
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
        if (!this.IsReady || _tcpSession is not { IsConnected: true })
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
                if (_chunkWorld!.TryGetPropAt(wx, wy, out MapProp candidate) && !candidate.Destructibility.IsDestroyed)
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
        lock (_worldGate)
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
        lock (_worldGate)
        {
            activeSlot = _inventory.GetSlot(_selectedSlot);
        }

        _ = _items.Rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? activeArchetype);
        ActionAnimationKind harvestKind = ResolveActionKind(activeArchetype);
        byte comboStep = _combo.Next(harvestKind, _comboClock);
        float harvestDuration = ResolveActionDuration(harvestKind, comboStep);
        _attackSwingTimer = harvestDuration;
        _currentAction = new ActionState(
            harvestKind,
            harvestDuration,
            harvestDuration,
            aimDir,
            activeSlot.ItemId,
            comboStep);

        _ = this.DispatchPropHarvestAsync(bestWx, bestWy);
        modifiedChunk = (Chunk2D.ToChunkCoord(bestWx), Chunk2D.ToChunkCoord(bestWy));
        return true;
    }

    /// <inheritdoc/>
    public bool TryPlaceStructure(int tileX, int tileY, StructureType structureType, StructureRotation rotation = StructureRotation.North)
    {
        if (!this.IsReady || _tcpSession is not { IsConnected: true } || structureType == StructureType.None)
        {
            return false;
        }

        if (_structures.Current is not { } catalog || !catalog.TryGet(structureType, out StructureDefinition def))
        {
            return false;
        }

        lock (_worldGate)
        {
            if (!_items.Rules.HasBuildToolForTier(_inventory.Slots, def.ToolTier))
            {
                return false;
            }
        }

        _ = this.DispatchStructurePlaceAsync(tileX, tileY, structureType, rotation);
        return true;
    }

    /// <inheritdoc/>
    public bool TryPlaceStructureBatch(ReadOnlySpan<(int X, int Y)> tiles, StructureType structureType, StructureRotation rotation = StructureRotation.North)
    {
        if (!this.IsReady || _tcpSession is not { IsConnected: true } || structureType == StructureType.None ||
            tiles.IsEmpty || tiles.Length > MapStructurePlaceBatch.MaxTiles)
        {
            return false;
        }

        if (_structures.Current is not { } catalog || !catalog.TryGet(structureType, out StructureDefinition def))
        {
            return false;
        }

        lock (_worldGate)
        {
            if (!_items.Rules.HasBuildToolForTier(_inventory.Slots, def.ToolTier))
            {
                return false;
            }
        }

        int[] xs = new int[tiles.Length];
        int[] ys = new int[tiles.Length];
        for (int i = 0; i < tiles.Length; i++)
        {
            xs[i] = tiles[i].X;
            ys[i] = tiles[i].Y;
        }

        _ = this.DispatchStructurePlaceBatchAsync(xs, ys, structureType, rotation);
        return true;
    }

    /// <inheritdoc/>
    public bool TryToggleDoor(int tileX, int tileY)
    {
        if (!this.IsReady || _tcpSession is not { IsConnected: true } ||
            !_chunkWorld!.Buildings.TryGetStructure(tileX, tileY, out StructureTile st) || st.Category != StructureCategory.Door)
        {
            return false;
        }

        _ = this.DispatchDoorToggleAsync(tileX, tileY);
        return true;
    }

    /// <inheritdoc/>
    public bool TryRepairStructure(int tileX, int tileY)
    {
        if (!this.IsReady || _tcpSession is not { IsConnected: true } || _chunkWorld is null ||
            !_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile st) || !st.IsOccupied)
        {
            return false;
        }

        _ = this.DispatchStructureRepairAsync(tileX, tileY);
        return true;
    }

    /// <inheritdoc/>
    public bool TryUninstallStructure(int tileX, int tileY)
    {
        if (!this.IsReady || _tcpSession is not { IsConnected: true } || _chunkWorld is null ||
            !_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile st) || !st.IsOccupied)
        {
            return false;
        }

        _ = this.DispatchStructureUninstallAsync(tileX, tileY);
        return true;
    }

    /// <inheritdoc/>
    public bool TryToggleNoRoof(int tileX, int tileY, bool noRoof)
    {
        if (!this.IsReady || _tcpSession is not { IsConnected: true } || _chunkWorld is null)
        {
            return false;
        }

        _ = this.DispatchRoofToggleAsync(tileX, tileY, noRoof);
        return true;
    }

    /// <inheritdoc/>
    public bool TryUpdateBuildPermission(string targetCharacterName, bool allow)
    {
        if (!this.IsReady || _tcpSession is not { IsConnected: true } || string.IsNullOrWhiteSpace(targetCharacterName))
        {
            return false;
        }

        _ = this.DispatchBuildPermissionUpdateAsync(targetCharacterName, allow);
        return true;
    }

    private void SendMoveInputAsync(Vector2 moveDir, bool sprint, bool jump = false) =>
        _ = this.DispatchMoveInputAsync(_clientTick, moveDir, sprint, jump);

    private async Task DispatchMoveInputAsync(uint tick, Vector2 moveDir, bool sprint, bool jump)
    {
        using PacketScope<EntityMoveInput> lease = PacketFactory<EntityMoveInput>.Acquire();
        EntityMoveInput p = lease.Value;
        p.ClientTick = tick;
        p.DirectionX = moveDir.X;
        p.DirectionY = moveDir.Y;
        p.Sprint = sprint;
        p.Jump = jump;
        await this.SendGameplayPacketAsync(p, DeliveryMethod.UnreliableSequenced, channel: 1).ConfigureAwait(false);
    }

    private async Task DispatchAttackInputAsync(ulong targetNetId, Vector2 aimWorldPosition, byte abilitySlot)
    {
        using PacketScope<EntityAttackInput> lease = PacketFactory<EntityAttackInput>.Acquire();
        EntityAttackInput p = lease.Value;
        p.TargetNetworkId = targetNetId;
        p.AimX = aimWorldPosition.X;
        p.AimY = aimWorldPosition.Y;
        p.AbilitySlot = abilitySlot;
        await this.SendGameplayPacketAsync(p, DeliveryMethod.ReliableUnordered, channel: 0).ConfigureAwait(false);
    }

    private async Task DispatchHotbarSlotAsync(byte slotIndex)
    {
        using PacketScope<SelectHotbarSlot> lease = PacketFactory<SelectHotbarSlot>.Acquire();
        lease.Value.SlotIndex = slotIndex;
        await this.SendTcpPacketAsync(lease.Value).ConfigureAwait(false);
    }

    private async Task DispatchMoveInventorySlotAsync(ushort fromSlot, ushort toSlot, ushort expectedItemId, ushort seq)
    {
        using PacketScope<MoveInventorySlot> lease = PacketFactory<MoveInventorySlot>.Acquire();
        MoveInventorySlot p = lease.Value;
        p.FromSlot = fromSlot;
        p.ToSlot = toSlot;
        p.ExpectedItemId = expectedItemId;
        p.SequenceId = seq;
        await this.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    private async Task DispatchDropInventoryItemAsync(ushort slotIndex, int quantity, ushort expectedItemId, ushort seq)
    {
        using PacketScope<DropInventoryItem> lease = PacketFactory<DropInventoryItem>.Acquire();
        DropInventoryItem p = lease.Value;
        p.SlotIndex = slotIndex;
        p.Quantity = quantity;
        p.ExpectedItemId = expectedItemId;
        p.SequenceId = seq;
        await this.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    private async Task DispatchSplitInventorySlotAsync(ushort fromSlot, ushort toSlot, ushort quantity, ushort expectedItemId, ushort seq)
    {
        using PacketScope<SplitInventorySlot> lease = PacketFactory<SplitInventorySlot>.Acquire();
        SplitInventorySlot p = lease.Value;
        p.FromSlot = fromSlot;
        p.ToSlot = toSlot;
        p.Quantity = quantity;
        p.ExpectedItemId = expectedItemId;
        p.SequenceId = seq;
        await this.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    private async Task DispatchSortInventoryAsync(ushort seq)
    {
        using PacketScope<SortInventory> lease = PacketFactory<SortInventory>.Acquire();
        lease.Value.SequenceId = seq;
        await this.SendTcpPacketAsync(lease.Value).ConfigureAwait(false);
    }

    private async Task DispatchDestroyInventoryItemAsync(ushort slotIndex, int quantity, ushort expectedItemId, ushort seq)
    {
        using PacketScope<DestroyInventoryItem> lease = PacketFactory<DestroyInventoryItem>.Acquire();
        DestroyInventoryItem p = lease.Value;
        p.SlotIndex = slotIndex;
        p.Quantity = quantity;
        p.ExpectedItemId = expectedItemId;
        p.SequenceId = seq;
        await this.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    private async Task DispatchStructureDemolishAsync(int tileX, int tileY)
    {
        using PacketScope<Carbon.Contracts.Maps.C2S.MapStructureDemolish> lease = PacketFactory<Carbon.Contracts.Maps.C2S.MapStructureDemolish>.Acquire();
        Carbon.Contracts.Maps.C2S.MapStructureDemolish p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        await this.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    private async Task DispatchAllocatePointAsync(PointAllocationKind kind, ushort targetId, byte amount)
    {
        using PacketScope<EntityAllocatePoint> lease = PacketFactory<EntityAllocatePoint>.Acquire();
        EntityAllocatePoint p = lease.Value;
        p.Kind = kind;
        p.TargetId = targetId;
        p.Amount = amount;
        await this.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    private async Task DispatchEquipSkillAsync(byte slotIndex, ushort skillId)
    {
        using PacketScope<EntityEquipSkill> lease = PacketFactory<EntityEquipSkill>.Acquire();
        EntityEquipSkill p = lease.Value;
        p.SlotIndex = slotIndex;
        p.SkillId = skillId;
        await this.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    private async Task DispatchRestRequestAsync(bool rest)
    {
        using PacketScope<EntityRestRequest> lease = PacketFactory<EntityRestRequest>.Acquire();
        lease.Value.Rest = rest;
        await this.SendTcpPacketAsync(lease.Value).ConfigureAwait(false);
    }

    private async Task DispatchPickupLootAsync(ulong lootNetworkId)
    {
        using PacketScope<EntityPickupLoot> lease = PacketFactory<EntityPickupLoot>.Acquire();
        lease.Value.LootNetworkId = lootNetworkId;
        await this.SendTcpPacketAsync(lease.Value).ConfigureAwait(false);
    }

    private async Task DispatchCraftItemAsync(ushort recipeId, ushort quantity)
    {
        using PacketScope<CraftItem> lease = PacketFactory<CraftItem>.Acquire();
        CraftItem p = lease.Value;
        p.RecipeId = recipeId;
        p.Quantity = quantity;
        await this.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    private async Task DispatchPropHarvestAsync(int tileX, int tileY)
    {
        using PacketScope<MapPropHarvest> lease = PacketFactory<MapPropHarvest>.Acquire();
        MapPropHarvest p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        await this.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    private async Task DispatchStructurePlaceAsync(int tileX, int tileY, StructureType structureType, StructureRotation rotation)
    {
        using PacketScope<MapStructurePlace> lease = PacketFactory<MapStructurePlace>.Acquire();
        MapStructurePlace p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        p.StructureType = (byte)structureType;
        p.Rotation = (byte)rotation;
        await this.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    private async Task DispatchStructurePlaceBatchAsync(int[] tileXs, int[] tileYs, StructureType structureType, StructureRotation rotation)
    {
        using PacketScope<MapStructurePlaceBatch> lease = PacketFactory<MapStructurePlaceBatch>.Acquire();
        MapStructurePlaceBatch p = lease.Value;
        p.TileXs = tileXs;
        p.TileYs = tileYs;
        p.StructureType = (byte)structureType;
        p.Rotation = (byte)rotation;
        await this.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    /// <summary>Requests boarding a world portal or Skyhaven airship/balloon dock (ADR-050).</summary>
    public Task RequestPortalInteractAsync(string targetWorldId, int portalTileX, int portalTileY) =>
        this.DispatchPortalInteractAsync(targetWorldId, portalTileX, portalTileY);

    private async Task DispatchPortalInteractAsync(string targetWorldId, int portalTileX, int portalTileY)
    {
        using PacketScope<PortalInteract> lease = PacketFactory<PortalInteract>.Acquire();
        PortalInteract p = lease.Value;
        p.TargetWorldId = targetWorldId;
        p.PortalTileX = portalTileX;
        p.PortalTileY = portalTileY;
        await this.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    private async Task DispatchDoorToggleAsync(int tileX, int tileY)
    {
        using PacketScope<MapDoorToggle> lease = PacketFactory<MapDoorToggle>.Acquire();
        MapDoorToggle p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        await this.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    private async Task DispatchStructureRepairAsync(int tileX, int tileY)
    {
        using PacketScope<MapStructureRepair> lease = PacketFactory<MapStructureRepair>.Acquire();
        MapStructureRepair p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        await this.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    private async Task DispatchStructureUninstallAsync(int tileX, int tileY)
    {
        using PacketScope<MapStructureUninstall> lease = PacketFactory<MapStructureUninstall>.Acquire();
        MapStructureUninstall p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        await this.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    private async Task DispatchRoofToggleAsync(int tileX, int tileY, bool noRoof)
    {
        using PacketScope<MapRoofToggle> lease = PacketFactory<MapRoofToggle>.Acquire();
        MapRoofToggle p = lease.Value;
        p.TileX = tileX;
        p.TileY = tileY;
        p.NoRoof = noRoof;
        await this.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    private async Task DispatchBuildPermissionUpdateAsync(string targetCharacterName, bool allow)
    {
        using PacketScope<MapBuildPermissionUpdate> lease = PacketFactory<MapBuildPermissionUpdate>.Acquire();
        MapBuildPermissionUpdate p = lease.Value;
        p.TargetCharacterName = targetCharacterName;
        p.Allow = allow;
        await this.SendTcpPacketAsync(p).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the swing animation for the held item: a tool chops or mines, a bow or staff shoots, a melee weapon slashes,
    /// and anything else (nothing held, a material, a piece of armour) is a punch.
    /// </summary>
    internal static ActionAnimationKind ResolveActionKind(ItemArchetype? archetype)
    {
        if (archetype is null)
        {
            return ActionAnimationKind.Punch;
        }

        if (archetype.Category == ItemCategory.Placeable)
        {
            return ActionAnimationKind.PlaceStructure;
        }

        if (archetype.Category == ItemCategory.Consumable)
        {
            return ActionAnimationKind.ConsumeItem;
        }

        if (archetype.Category == ItemCategory.Tool)
        {
            return (archetype.Capabilities & ToolCapabilities.MineMineral) != 0
                ? ActionAnimationKind.PickaxeMine
                : ActionAnimationKind.AxeChop;
        }

        if (archetype.Category == ItemCategory.Weapon && archetype.ProjectileSpeed > 0f)
        {
            return (archetype.Capabilities & ToolCapabilities.MagicFocus) != 0
                ? ActionAnimationKind.StaffCast
                : ActionAnimationKind.BowShot;
        }

        return archetype.Category == ItemCategory.Weapon ? ActionAnimationKind.SwordSlash : ActionAnimationKind.Punch;
    }

    private static ActionAnimationKind MapSkillAnimKind(SkillAnimArchetype anim) => anim switch
    {
        SkillAnimArchetype.SpinSlash => ActionAnimationKind.SpinSlash,
        SkillAnimArchetype.ArcaneWave => ActionAnimationKind.ArcaneWave,
        SkillAnimArchetype.EarthSlam => ActionAnimationKind.EarthSlam,
        SkillAnimArchetype.ShadowDash => ActionAnimationKind.ShadowDash,
        SkillAnimArchetype.VolleyShot => ActionAnimationKind.VolleyShot,
        SkillAnimArchetype.FlameBurst => ActionAnimationKind.FlameBurst,
        SkillAnimArchetype.LightningStrike => ActionAnimationKind.LightningStrike,
        SkillAnimArchetype.GuardAegis => ActionAnimationKind.GuardAegis,
        SkillAnimArchetype.UnarmedFist or SkillAnimArchetype.BladeEdge or SkillAnimArchetype.StaffFocus or
        SkillAnimArchetype.BowString or SkillAnimArchetype.AxeCleaver or SkillAnimArchetype.PickaxeStrike or
        SkillAnimArchetype.SelfAura or _ => ActionAnimationKind.SelfAura,
    };

    /// <summary>
    /// Gets the local action length: a hero attack lasts its <see cref="HeroAttackTiming"/> (the clip and the server's
    /// damage tick line up, <c>docs/art/combat-animation.md</c> §3.1); skills and other actions keep fixed lengths.
    /// </summary>
    internal static float ResolveActionDuration(ActionAnimationKind kind, byte comboStep)
    {
        HeroAttackTiming timing = HeroAttackTiming.For(HeroAttackTiming.StyleOf(kind, comboStep));
        return timing.Total > 0f ? timing.Total : ResolveFixedActionDuration(kind);
    }

    private static float ResolveFixedActionDuration(ActionAnimationKind kind) => kind switch
    {
        ActionAnimationKind.AxeChop => 0.30f,
        ActionAnimationKind.PickaxeMine => 0.30f,
        ActionAnimationKind.BowShot => 0.26f,
        ActionAnimationKind.StaffCast => 0.28f,
        ActionAnimationKind.ConsumeItem => 0.24f,
        ActionAnimationKind.PlaceStructure => 0.20f,
        ActionAnimationKind.SpinSlash => 0.42f,
        ActionAnimationKind.ArcaneWave => 0.45f,
        ActionAnimationKind.SelfAura => 0.48f,
        ActionAnimationKind.EarthSlam => 0.46f,
        ActionAnimationKind.ShadowDash => 0.32f,
        ActionAnimationKind.VolleyShot => 0.30f,
        ActionAnimationKind.FlameBurst => 0.38f,
        ActionAnimationKind.LightningStrike => 0.38f,
        ActionAnimationKind.GuardAegis => 0.48f,
        ActionAnimationKind.SwordSlash
            or ActionAnimationKind.MonsterStrike
            or ActionAnimationKind.MonsterBowShot
            or ActionAnimationKind.MonsterSpellCast
            or ActionAnimationKind.MonsterHeavySlam
            or ActionAnimationKind.Punch
            or ActionAnimationKind.None
            or _ => 0.24f,
    };
}
