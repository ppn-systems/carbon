// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Definitions;
using Carbon.Prediction.Remote;
using Carbon.Progression.Actors;
using Carbon.Progression.Skills;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>
/// Everybody else in the replicated world: applies the server's entity and combat packets, advances their animations,
/// builds the views the frame draws and keeps the targeted entity.
/// </summary>
internal sealed class RemoteEntitySession : SessionFeature
{
    private const double InterpolationDelaySeconds = 0.065;

    private readonly RemoteViewBuffer _remoteViewsA = new();
    private readonly RemoteViewBuffer _remoteViewsB = new();
    private readonly VillagerAttention _attention = new();
    private readonly PetSettling _settling = new();
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly LocalPlayerState _local;
    private readonly ServerClock _clock;
    private readonly SyncedItemCatalog _items;
    private readonly SyncedSkillCatalog _skills;
    private readonly SyncedNpcCatalog _npcs;
    private readonly EntityNameKeys _entityNames;
    private readonly StatusEffectState _statusEffects;
    private readonly LocalActionState _action;
    private readonly PendingCorrection _correction;
    private readonly SessionFeedback _feedback;
    private readonly Action<Vector2, byte> _fireworks;
    private readonly Action _killedByLocalPlayer;
    private IReadOnlyList<RemoteEntityView> _cachedRemoteViews = [];
    private bool _remoteViewsDirty = true;
    private int _remoteViewsTextVersion;

    /// <summary>Initializes an empty view of the others.</summary>
    public RemoteEntitySession(
        ReplicatedWorld world,
        LocalAvatar avatar,
        LocalPlayerState local,
        ServerClock clock,
        SyncedItemCatalog items,
        SyncedSkillCatalog skills,
        SyncedNpcCatalog npcs,
        EntityNameKeys entityNames,
        StatusEffectState statusEffects,
        LocalActionState action,
        PendingCorrection correction,
        SessionFeedback feedback,
        Action<Vector2, byte> fireworks,
        Action killedByLocalPlayer)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _skills = skills ?? throw new ArgumentNullException(nameof(skills));
        _npcs = npcs ?? throw new ArgumentNullException(nameof(npcs));
        _entityNames = entityNames ?? throw new ArgumentNullException(nameof(entityNames));
        _statusEffects = statusEffects ?? throw new ArgumentNullException(nameof(statusEffects));
        _action = action ?? throw new ArgumentNullException(nameof(action));
        _correction = correction ?? throw new ArgumentNullException(nameof(correction));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
        _fireworks = fireworks ?? throw new ArgumentNullException(nameof(fireworks));
        _killedByLocalPlayer = killedByLocalPlayer ?? throw new ArgumentNullException(nameof(killedByLocalPlayer));
    }

    /// <summary>Gets the targeted entity, 0 for none.</summary>
    public ulong LockedTargetNetworkId { get; private set; }

    /// <summary>Drops the target when it is gone or dead.</summary>
    public void DropLostTargetLocked()
    {
        if (this.LockedTargetNetworkId != 0UL &&
            (!_world.RemoteEntities.TryGetValue(this.LockedTargetNetworkId, out RemoteEntityState? lockedState) ||
             lockedState.CurrentHealth <= 0f))
        {
            this.LockedTargetNetworkId = 0UL;
        }
    }

    /// <summary>Forgets the built views, so the next read starts from the entities that are there now.</summary>
    public void InvalidateLocked()
    {
        _cachedRemoteViews = [];
        _remoteViewsDirty = true;
    }

    /// <summary>Forgets the built views and the target.</summary>
    public void ResetLocked()
    {
        this.InvalidateLocked();
        this.LockedTargetNetworkId = 0UL;
    }

    /// <summary>Gets the other entities as the frame draws them.</summary>
    public IReadOnlyList<RemoteEntityView> Views
    {
        get
        {
            lock (_world.Gate)
            {
                ILocalizer text = GameText.Current;
                if (!_remoteViewsDirty && _remoteViewsTextVersion == text.Version)
                {
                    return _cachedRemoteViews;
                }

                // Alternate between two buffers so the list returned last time is not rewritten under its reader.
                RemoteViewBuffer target = ReferenceEquals(_cachedRemoteViews, _remoteViewsA) ? _remoteViewsB : _remoteViewsA;
                target.Clear();
                double renderTime = Math.Max(0.0, _clock.Time - InterpolationDelaySeconds);
                foreach (KeyValuePair<ulong, RemoteEntityState> kvp in _world.RemoteEntities)
                {
                    target.Add(this.BuildRemoteView(kvp.Value, text, renderTime));
                }

                _cachedRemoteViews = target;
                _remoteViewsDirty = false;
                _remoteViewsTextVersion = text.Version;
                return _cachedRemoteViews;
            }
        }
    }

    /// <summary>Copies the monsters that are playing their death.</summary>
    public int CopyDyingMonstersTo(Span<DyingMonsterView> destination)
    {
        lock (_world.Gate)
        {
            return _world.MonsterDeaths.CopyDyingTo(destination);
        }
    }

    /// <summary>Advances remote entities by one frame: dying monsters, spawn age and hit-flash decay.</summary>
    /// <param name="fdt">Frame delta in seconds.</param>
    public void Advance(float fdt)
    {
        lock (_world.Gate)
        {
            this.AdvanceLocked(fdt);
        }
    }

    /// <summary>Holds every arrival to the frames of a capture: each call is <paramref name="step"/> seconds of it.</summary>
    public void HoldArrivals(float step)
    {
        lock (_world.Gate)
        {
            foreach (KeyValuePair<ulong, RemoteEntityState> kvp in _world.RemoteEntities)
            {
                RemoteEntityState rs = kvp.Value;
                if (float.IsFinite(rs.ArrivalSeconds))
                {
                    rs.HeldArrivalSeconds = rs.HeldArrivalSeconds < 0f ? 0f : rs.HeldArrivalSeconds + step;
                    rs.ArrivalSeconds = rs.HeldArrivalSeconds;
                }
            }
        }
    }

    /// <summary>Advances remote entities under the world lock and marks the views stale when any is shown.</summary>
    public void AdvanceLocked(float fdt)
    {
        _world.MonsterDeaths.Advance(fdt);
        _attention.Advance(fdt, _world.RemoteEntities, _avatar.IsReady ? _avatar.PositionLocked : null);
        _settling.Advance(fdt, _world.RemoteEntities, _avatar.IsReady ? (_avatar.PositionLocked, _action.Facing) : null, _world.ChunkWorld);

        foreach (KeyValuePair<ulong, RemoteEntityState> kvp in _world.RemoteEntities)
        {
            RemoteEntityState rs = kvp.Value;
            rs.SpawnAgeSeconds += fdt;
            rs.ArrivalSeconds += fdt;
            if (rs.AttackAnimTimer > 0f)
            {
                rs.AttackAnimTimer = rs.Run.Advance(
                    rs.ActiveActionKind, rs.AttackAnimTimer, rs.AttackAnimDuration, fdt, ActorGait.IsDrawnWalking(rs.Velocity));
                if (rs.AttackAnimTimer <= 0f)
                {
                    rs.ActiveActionKind = ActionAnimationKind.None;
                }
            }

            if (rs.HitFlashTimer > 0f)
            {
                rs.HitFlashTimer = MathF.Max(0f, rs.HitFlashTimer - fdt);
            }

            if (rs.LootProtectionRemaining > 0f)
            {
                rs.LootProtectionRemaining = MathF.Max(0f, rs.LootProtectionRemaining - fdt);
            }

            if (rs.AttackStrikeSeconds is float sinceStrike)
            {
                rs.AttackStrikeSeconds = sinceStrike + fdt;
            }

            if (rs.AttackPhase != AttackPhase.None)
            {
                // Advance the announced phase locally; hold the last pose until the next phase packet arrives.
                rs.AttackPhaseElapsed = MathF.Min(rs.AttackPhaseDuration, rs.AttackPhaseElapsed + fdt);
            }
        }

        if (_world.RemoteEntities.Count > 0 || _cachedRemoteViews.Count > 0)
        {
            _remoteViewsDirty = true;
        }
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public void SetLockedTarget(ulong networkId)
    {
        lock (_world.Gate)
        {
            if (networkId == 0UL || !_world.RemoteEntities.TryGetValue(networkId, out RemoteEntityState? target) || target.CurrentHealth <= 0f)
            {
                this.LockedTargetNetworkId = 0UL;
                return;
            }

            this.LockedTargetNetworkId = networkId;
        }
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool CycleNearestHostileTarget(float maxRange = 340f)
    {
        if (!_avatar.IsReady)
        {
            return false;
        }

        Vector2 pos = _avatar.Position;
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
                this.LockedTargetNetworkId = 0UL;
                return false;
            }

            candidates.Sort(static (a, b) => a.DistSq.CompareTo(b.DistSq));
            int nextIndex = 0;
            if (this.LockedTargetNetworkId != 0UL)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (candidates[i].NetworkId == this.LockedTargetNetworkId)
                    {
                        nextIndex = (i + 1) % candidates.Count;
                        break;
                    }
                }
            }

            this.LockedTargetNetworkId = candidates[nextIndex].NetworkId;
            return true;
        }
    }

    public void OnEntitySpawn(EntitySpawn pkt)
    {
        if (pkt.NetworkId == _avatar.NetworkId)
        {
            lock (_world.Gate)
            {
                _local.ApplyLocalSpawn(pkt);
            }

            return;
        }

        RemoteEntityState state = RemoteEntityState.FromSpawn(
            pkt,
            _entityNames.Resolve(pkt.Kind, pkt.ArchetypeId, pkt.LootCurrency, pkt.Kind == EntityKind.Npc ? _npcs.Current.GetSpec(pkt.ArchetypeId).Name : null));

        lock (_world.Gate)
        {
            EntitySnapshotApplier.ApplySpawn(state, _clock.Time, _world.RemoteEntities, _avatar.Position);
            _remoteViewsDirty = true;
        }
    }

    public void OnEntityDespawn(EntityDespawn pkt)
    {
        lock (_world.Gate)
        {
            if (_world.RemoteEntities.Remove(pkt.NetworkId, out RemoteEntityState? removed))
            {
                double renderTime = Math.Max(0.0, _clock.Time - InterpolationDelaySeconds);
                RemoteEntityView view = this.BuildRemoteView(removed, GameText.Current, renderTime);
                if (IsKilledMonster(removed))
                {
                    _world.MonsterDeaths.RecordKilled(in view);
                }
                else if (removed.Kind == EntityKind.Monster)
                {
                    _world.MonsterDeaths.StashRecentDespawn(in view);
                }
            }

            _remoteViewsDirty = true;
            if (pkt.NetworkId == this.LockedTargetNetworkId)
            {
                this.LockedTargetNetworkId = 0UL;
            }
        }
    }

    public void OnEntityEquipmentChanged(EntityEquipmentChanged pkt)
    {
        lock (_world.Gate)
        {
            if (pkt.NetworkId == _avatar.NetworkId)
            {
                _local.Power = Math.Max(100UL, pkt.Power);
                if (pkt.MaxHealth > 0f)
                {
                    _local.MaxHealth = MathF.Max(1f, pkt.MaxHealth);
                }

                return;
            }

            if (_world.RemoteEntities.TryGetValue(pkt.NetworkId, out RemoteEntityState? state))
            {
                state.ApplyEquipment(pkt);

                _remoteViewsDirty = true;
            }
        }
    }

    public void OnSkillCastBroadcast(SkillCastBroadcast pkt)
    {
        // A firework is seen by everyone near, its own lighter included. The aim point is 64 units above where it was lit.
        if (AbilityInputEncoding.TryDecodeFireworkCast(pkt.AbilitySlot, out byte firework))
        {
            _fireworks(new Vector2(pkt.AimX, pkt.AimY + 64f), firework);
            return;
        }

        lock (_world.Gate)
        {
            if (pkt.CasterNetworkId != _avatar.NetworkId &&
                _world.RemoteEntities.TryGetValue(pkt.CasterNetworkId, out RemoteEntityState? caster))
            {
                Vector2 delta = new(pkt.AimX - caster.Position.X, pkt.AimY - caster.Position.Y);
                if (delta.LengthSquared() > 1e-4f)
                {
                    caster.FacingDir = Vector2.Normalize(delta);
                }

                float impactDistance = 0f;
                if (AbilityInputEncoding.TryDecodePlayerProjectileCast(pkt.AbilitySlot, out byte projArch))
                {
                    caster.ActiveActionKind = projArch is 2 or 6 ? ActionAnimationKind.StaffCast : ActionAnimationKind.BowShot;
                }
                else if (AbilityInputEncoding.TryDecodeMonsterProjectileCast(pkt.AbilitySlot, out byte mProjArch))
                {
                    caster.ActiveActionKind = mProjArch == 5
                        ? ActionAnimationKind.MonsterBowShot
                        : ActionAnimationKind.MonsterSpellCast;
                }
                else if (AbilityInputEncoding.TryDecodeMonsterMeleeCast(pkt.AbilitySlot, out _))
                {
                    caster.ActiveActionKind = caster.ArchetypeId is WorldActorCatalog.RockGolem or WorldActorCatalog.CrimsonDemon
                        ? ActionAnimationKind.MonsterHeavySlam
                        : ActionAnimationKind.MonsterStrike;
                }
                else if (_skills.Current.TryGet(pkt.AbilitySlot, out SkillDefinition? skillDef) && skillDef is not null)
                {
                    caster.ActiveActionKind = ActionAnimationRules.MapSkillAnimKind(skillDef.AnimArchetype);
                    Vector2 aimDir = delta.LengthSquared() > 1e-4f ? Vector2.Normalize(delta) : caster.FacingDir;
                    SkillSpec remoteSpec = skillDef.EvaluateRank(Math.Max((byte)1, pkt.SkillRank));
                    impactDistance = SkillVfx.ImpactDistance(caster.Position, new Vector2(pkt.AimX, pkt.AimY), skillDef, in remoteSpec);
                    SkillVfx.Emit(
                        _feedback.Vfx,
                        caster.Position,
                        new Vector2(pkt.AimX, pkt.AimY),
                        aimDir,
                        skillDef,
                        in remoteSpec,
                        caster.NetworkId,
                        followLocal: false);
                }
                else
                {
                    caster.ActiveActionKind = ActionAnimationKind.SwordSlash;
                }

                caster.StartSwing(caster.ActiveActionKind, _action.Clock);
                caster.ImpactDistance = impactDistance;
                _remoteViewsDirty = true;
            }
        }
    }

    /// <summary>Takes what another player does with their hands (ADR-135).</summary>
    public void OnPlayerActed(PlayerActed pkt)
    {
        lock (_world.Gate)
        {
            if (pkt.NetworkId == _avatar.NetworkId ||
                !_world.RemoteEntities.TryGetValue(pkt.NetworkId, out RemoteEntityState? actor))
            {
                return;
            }

            _ = _items.Rules.Items.TryGet(pkt.ItemId, out ItemArchetype? held);
            ActionAnimationKind kind = ActionAnimationRules.KindOf(pkt.Act, held);
            if (kind == ActionAnimationKind.None)
            {
                return;
            }

            Vector2 delta = new(pkt.AimX - actor.Position.X, pkt.AimY - actor.Position.Y);
            if (float.IsFinite(delta.X) && float.IsFinite(delta.Y) && delta.LengthSquared() > 1e-4f)
            {
                actor.FacingDir = Vector2.Normalize(delta);
            }

            actor.StartSwing(kind, _action.Clock);
            actor.ActItemId = pkt.ItemId;
            _remoteViewsDirty = true;
        }
    }

    public void OnEntityAttackPhase(EntityAttackPhase pkt)
    {
        lock (_world.Gate)
        {
            if (!_world.RemoteEntities.TryGetValue(pkt.NetworkId, out RemoteEntityState? attacker))
            {
                return;
            }

            attacker.ApplyAttackPhase(pkt, _clock.TickRate);
            if (pkt.Phase == AttackPhase.Active && pkt.VisualVfxId != 0 && Enum.IsDefined((VfxClipId)pkt.VisualVfxId))
            {
                Vector2 vfxPos = pkt.AttackKind is AttackKind.Spell or AttackKind.Leap
                    ? attacker.AttackTarget
                    : attacker.Position + (attacker.AttackDirection * 22f);
                float rotation = MathF.Atan2(attacker.AttackDirection.Y, attacker.AttackDirection.X);
                float vfxScale = pkt.AreaRadius > 1f ? Math.Clamp(pkt.AreaRadius / 46f, 0.85f, 2.5f) : 1.0f;
                _feedback.Vfx.Add(new WorldVfxEvent((VfxClipId)pkt.VisualVfxId, vfxPos, rotation, vfxScale));
            }
            else if (pkt.Phase == AttackPhase.Windup &&
                     attacker.Rank >= MonsterRank.Elite &&
                     pkt.AttackKind is AttackKind.Spell or AttackKind.Leap)
            {
                // Both sheets are the caster's: they last as long as the windup and go with it when it dies.
                float windupSecs = pkt.PhaseDurationTicks / (float)Math.Max(1, (int)_clock.TickRate);
                float sheetSecs = windupSecs > 0.1f ? windupSecs : 0.65f;
                _feedback.Vfx.Add(new WorldVfxEvent(
                    VfxClipId.SymbolWarningSmall,
                    attacker.Position + new Vector2(0f, -26f),
                    0f,
                    0.95f,
                    DurationOverrideSeconds: sheetSecs,
                    CasterEntityId: pkt.NetworkId));
                float ringScale = pkt.AreaRadius > 1f ? Math.Clamp(pkt.AreaRadius / 48f, 0.75f, 2.0f) : 1.0f;
                _feedback.Vfx.Add(new WorldVfxEvent(
                    VfxClipId.ChargeUpSmall,
                    attacker.AttackTarget,
                    0f,
                    ringScale,
                    DurationOverrideSeconds: sheetSecs,
                    CasterEntityId: pkt.NetworkId));
            }

            _remoteViewsDirty = true;
        }
    }

    public void OnEntityDeltaBatch(EntityDeltaBatch pkt)
    {
        double snapshotTime = pkt.ServerTick / (double)_clock.TickRate;
        lock (_world.Gate)
        {
            _clock.Advance(snapshotTime);
            _correction.Set(pkt.LastProcessedClientTick, new Vector2(pkt.SelfPositionX, pkt.SelfPositionY));

            EntitySnapshotApplier.ApplyDeltaBatch(pkt, snapshotTime, _avatar.NetworkId, _local, _world.RemoteEntities);
            _remoteViewsDirty = true;
        }
    }

    /// <summary>Seconds the red hit vignette fades over (visual only) after the local player is hit.</summary>

    public void OnCombatHit(CombatHit pkt)
    {
        lock (_world.Gate)
        {
            _remoteViewsDirty = true;
            Vector2 worldPos = _avatar.PositionLocked;
            float defenderMax = 0f;

            if (pkt.DefenderNetworkId == _avatar.NetworkId)
            {
                _local.Health = pkt.RemainingHealth;
                defenderMax = _local.MaxHealth;
                if (pkt.Damage > 0f)
                {
                    _action.HitFlashTimer = 0.16f;
                    _action.VignetteTimer = IWorldCombatView.HitVignetteFadeSeconds;
                }

                if (pkt.IsKilled)
                {
                    this.LockedTargetNetworkId = 0UL;
                    _feedback.Combat.Add(new CombatFeedbackEvent(
                        worldPos + new Vector2(0f, -20f),
                        0f,
                        IsCritical: true,
                        IsHeal: false,
                        Label: GameText.Get("hud.slain_short")));
                }
            }
            else if (_world.RemoteEntities.TryGetValue(pkt.DefenderNetworkId, out RemoteEntityState? defenderState))
            {
                defenderState.CurrentHealth = pkt.RemainingHealth;
                defenderMax = defenderState.MaxHealth;
                worldPos = defenderState.Position;
                if (pkt.Damage > 0f && CombatPacketViews.FlashesDefenderOnArrival(pkt.AttackerNetworkId, _avatar.NetworkId))
                {
                    defenderState.HitFlashTimer = 0.16f;
                }

                if (pkt.IsKilled)
                {
                    defenderState.IsKilled = true;
                    defenderState.CurrentHealth = 0f;
                    if (pkt.DefenderNetworkId == this.LockedTargetNetworkId)
                    {
                        this.LockedTargetNetworkId = 0UL;
                    }

                    // Promote killed monsters immediately instead of waiting for TCP EntityDespawn so moving
                    // targets cannot have health overwritten by an older in-flight delta or vanish silently.
                    if (defenderState.Kind == EntityKind.Monster)
                    {
                        double renderTime = Math.Max(0.0, _clock.Time - InterpolationDelaySeconds);
                        RemoteEntityView dyingView = this.BuildRemoteView(defenderState, GameText.Current, renderTime);
                        _ = _world.RemoteEntities.Remove(pkt.DefenderNetworkId);
                        _world.MonsterDeaths.RecordKilled(in dyingView);
                    }
                }
            }
            else if (pkt.IsKilled && _world.MonsterDeaths.TryPromoteRecentDespawnToKilled(pkt.DefenderNetworkId, out RemoteEntityView killedStashed))
            {
                worldPos = killedStashed.Position;
                defenderMax = killedStashed.MaxHealth;
                if (pkt.DefenderNetworkId == this.LockedTargetNetworkId)
                {
                    this.LockedTargetNetworkId = 0UL;
                }
            }
            else if (!pkt.IsKilled && _world.MonsterDeaths.TryPeekRecentDespawn(pkt.DefenderNetworkId, out RemoteEntityView peeked))
            {
                worldPos = peeked.Position;
                defenderMax = peeked.MaxHealth;
            }

            // A player's swing starts with their act (ADR-135); only a pet's starts with its hit.
            if (_world.RemoteEntities.TryGetValue(pkt.AttackerNetworkId, out RemoteEntityState? attackerState) &&
                PetSwingRules.StartsSwing(pkt.AttackerNetworkId, pkt.DefenderNetworkId, pkt.StatusEffectId, pkt.Damage, pkt.IsKilled, attackerState.Kind))
            {
                Vector2 aimDelta = worldPos - attackerState.Position;
                if (aimDelta.LengthSquared() > 1e-4f)
                {
                    attackerState.FacingDir = Vector2.Normalize(aimDelta);
                }

                attackerState.StartSwing(ActionAnimationKind.MonsterStrike, _action.Clock);
            }

            if (CombatPacketViews.ToStrikeImpact(pkt.AttackerNetworkId, pkt.DefenderNetworkId, _avatar.NetworkId, worldPos, pkt.Damage, defenderMax, pkt.IsCritical, pkt.IsKilled) is StrikeImpactEvent strike)
            {
                _feedback.StrikeImpacts.Add(strike);
            }

            if (pkt.StatusEffectId > 0 &&
                !pkt.IsKilled &&
                _statusEffects.Definitions.TryGet(pkt.StatusEffectId, out StatusEffectDefinition stunDef) &&
                stunDef.Stun)
            {
                _feedback.Vfx.Add(new WorldVfxEvent(
                    VfxClipId.StunnedStars,
                    worldPos + new Vector2(0f, -22f),
                    0f,
                    0.95f,
                    DurationOverrideSeconds: MathF.Max(0.45f, stunDef.DurationSeconds)));
            }

            bool isHeal = pkt.Damage < 0f;
            float mag = MathF.Abs(pkt.Damage);
            _feedback.Combat.Add(new CombatFeedbackEvent(
                worldPos,
                mag,
                pkt.IsCritical,
                isHeal,
                pkt.Damage == 0f && !pkt.IsKilled ? GameText.Get("character.miss") : null, // 0-damage non-kill = dodge (ADR-021)
                pkt.StatusEffectId,
                pkt.DefenderNetworkId == _avatar.NetworkId,
                pkt.StatusEffectLevel,
                TargetNetworkId: pkt.DefenderNetworkId));
        }

        if (pkt.IsKilled && pkt.AttackerNetworkId == _avatar.NetworkId)
        {
            _killedByLocalPlayer();
        }
    }

    private RemoteEntityView BuildRemoteView(RemoteEntityState s, ILocalizer text, double renderTime)
    {
        double sampleTime = s.Kind == EntityKind.Projectile ? _clock.Time : renderTime;
        TransformSnapshot sampled = s.Interpolation.Count > 0
            ? s.Interpolation.Sample(sampleTime, maxExtrapolationSeconds: 0.1f)
            : new TransformSnapshot(0.0, s.Position, s.Velocity);
        Vector2 viewPos = s.Interpolation.Count > 0 ? sampled.Position : s.Position;
        Vector2 viewVel = s.Interpolation.Count > 0 ? sampled.Velocity : s.Velocity;
        float viewJumpHeight = s.Interpolation.Count > 0 ? sampled.JumpHeight : s.JumpHeight;

        return new RemoteEntityView(
            s.NetworkId,
            s.Kind,
            s.NameKey is not null && text.TryGet(s.NameKey, out string localizedName) ? localizedName : s.Name,
            viewPos,
            viewVel,
            s.Radius,
            s.CurrentHealth,
            s.MaxHealth,
            s.ArchetypeId,
            s.Regard?.Facing(s.FacingDir) ?? s.Repose?.Facing(s.FacingDir) ?? s.FacingDir,
            s.AttackAnimTimer,
            s.AttackAnimDuration,
            s.HitFlashTimer,
            s.EquippedHeadId,
            s.EquippedChestId,
            s.EquippedLegsId,
            s.EquippedFeetId,
            s.EquippedWeaponId,
            s.Level,
            s.LootCount,
            s.WeaponUpgradeLevel,
            s.ActiveActionKind,
            s.BuildAttackView(),
            s.LootCurrency,
            this.IsLootLockedForLocalPlayer(s),
            s.ComboStep,
            s.Look,
            s.Rank,
            viewJumpHeight,
            s.SpawnAgeSeconds,
            s.WeaponEnchantLines,
            s.ArmorFx,
            s.VisualEffects,
            s.Power,
            s.ImpactDistance,
            s.ArrivalSeconds,
            s.ActItemId,
            s.Repose?.Posture ?? default);
    }

    /// <summary>
    /// A monster that despawns at or below 2% of its max health counts as killed. Health 0 is the normal kill;
    /// the 2% threshold covers the case where the final health update is ordered after the despawn and the
    /// client only saw a near-zero value. A monster that merely left the Area of Interest keeps its health and vanishes at once.
    /// </summary>
    private static bool IsKilledMonster(RemoteEntityState s) =>
        s.Kind == EntityKind.Monster && (s.IsKilled || (s.MaxHealth > 0f && s.CurrentHealth <= s.MaxHealth * 0.02f));

    /// <summary>Gets whether ground loot <paramref name="s"/> is still reserved for another player (ADR-019); the server decides.</summary>
    private bool IsLootLockedForLocalPlayer(RemoteEntityState s) =>
        s.LootOwnerNetworkId != 0UL && s.LootOwnerNetworkId != _avatar.NetworkId && s.LootProtectionRemaining > 0f;

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<EntitySpawn>(this.OnEntitySpawn));
        subscriptions.Add(tcp.On<EntityDespawn>(this.OnEntityDespawn));
        subscriptions.Add(tcp.On<EntityDeltaBatch>(this.OnEntityDeltaBatch));
        subscriptions.Add(tcp.On<CombatHit>(this.OnCombatHit));
        subscriptions.Add(tcp.On<EntityEquipmentChanged>(this.OnEntityEquipmentChanged));
        subscriptions.Add(tcp.On<SkillCastBroadcast>(this.OnSkillCastBroadcast));
        subscriptions.Add(tcp.On<PlayerActed>(this.OnPlayerActed));
        subscriptions.Add(tcp.On<EntityAttackPhase>(this.OnEntityAttackPhase));
    }

    /// <inheritdoc/>
    public override void SubscribeDatagrams(DatagramSession udp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(udp.On<EntityDeltaBatch>(this.OnEntityDeltaBatch));
        subscriptions.Add(udp.On<CombatHit>(this.OnCombatHit));
        subscriptions.Add(udp.On<EntitySpawn>(this.OnEntitySpawn));
        subscriptions.Add(udp.On<EntityDespawn>(this.OnEntityDespawn));
        subscriptions.Add(udp.On<EntityEquipmentChanged>(this.OnEntityEquipmentChanged));
        subscriptions.Add(udp.On<SkillCastBroadcast>(this.OnSkillCastBroadcast));
        subscriptions.Add(udp.On<EntityAttackPhase>(this.OnEntityAttackPhase));
    }
}
