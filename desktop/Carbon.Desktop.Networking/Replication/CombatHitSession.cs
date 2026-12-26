// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>Every blow: who is wounded or dies of it, who swings, and the numbers and effects it shows.</summary>
internal sealed class CombatHitSession : SessionFeature
{
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly ServerClock _clock;
    private readonly FramePictures _pictures;
    private readonly StatusEffectState _statusEffects;
    private readonly SessionFeedback _feedback;
    private readonly OwnBlows _own;

    /// <summary>Initializes the feature.</summary>
    /// <param name="world">The replicated world.</param>
    /// <param name="avatar">The local avatar.</param>
    /// <param name="clock">The server clock, which dates a death.</param>
    /// <param name="pictures">The pictures, for the one a killed monster dies with.</param>
    /// <param name="statusEffects">The status definitions, which say what stuns.</param>
    /// <param name="feedback">Where numbers, effects and impacts go.</param>
    /// <param name="own">The own hero's part.</param>
    public CombatHitSession(
        ReplicatedWorld world,
        LocalAvatar avatar,
        ServerClock clock,
        FramePictures pictures,
        StatusEffectState statusEffects,
        SessionFeedback feedback,
        OwnBlows own)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _pictures = pictures ?? throw new ArgumentNullException(nameof(pictures));
        _statusEffects = statusEffects ?? throw new ArgumentNullException(nameof(statusEffects));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
        _own = own ?? throw new ArgumentNullException(nameof(own));
    }

    public void OnCombatHit(CombatHit pkt)
    {
        lock (_world.Gate)
        {
            _world.Entities.Changed();
            Vector2 worldPos = _avatar.PositionLocked;
            float defenderMax = 0f;

            if (pkt.DefenderNetworkId == _avatar.NetworkId)
            {
                defenderMax = _own.TakeLocked(pkt, worldPos);
                if (pkt.IsKilled)
                {
                    _world.Entities.Target.ReleaseLocked();
                }
            }
            else if (_world.Entities.TryGet(pkt.DefenderNetworkId, out RemoteEntityState? defenderState))
            {
                defenderState.Wound(pkt.RemainingHealth);
                defenderMax = defenderState.MaxHealth;
                worldPos = defenderState.Position;
                if (pkt.Damage > 0f && CombatPacketViews.FlashesDefenderOnArrival(pkt.AttackerNetworkId, _avatar.NetworkId))
                {
                    defenderState.Flash();
                }

                if (pkt.IsKilled)
                {
                    defenderState.Die(_clock.Time);
                    _world.Entities.Target.ReleaseIfLocked(pkt.DefenderNetworkId);

                    // Promote killed monsters immediately instead of waiting for TCP EntityDespawn so moving
                    // targets cannot have health overwritten by an older in-flight delta or vanish silently.
                    if (defenderState.Kind == EntityKind.Monster)
                    {
                        RemoteEntityView dyingView = _pictures.OfLocked(defenderState);
                        _world.Entities.Slain(in dyingView);
                    }
                }
            }
            else if (pkt.IsKilled && _world.Entities.TryKillDeparted(pkt.DefenderNetworkId, out RemoteEntityView killedStashed))
            {
                worldPos = killedStashed.Position;
                defenderMax = killedStashed.MaxHealth;
            }
            else if (!pkt.IsKilled && _world.Entities.TryFindDeparted(pkt.DefenderNetworkId, out RemoteEntityView peeked))
            {
                worldPos = peeked.Position;
                defenderMax = peeked.MaxHealth;
            }

            // A player's swing starts with their act (ADR-135); only a pet's starts with its hit.
            if (_world.Entities.TryGet(pkt.AttackerNetworkId, out RemoteEntityState? attackerState) &&
                PetSwingRules.StartsSwing(pkt.AttackerNetworkId, pkt.DefenderNetworkId, pkt.StatusEffectId, pkt.Damage, pkt.IsKilled, attackerState.Kind))
            {
                attackerState.TurnTowards(worldPos);
                attackerState.Swing(ActionAnimationKind.MonsterStrike);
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
                TargetNetworkId: pkt.DefenderNetworkId,
                AttackerNetworkId: pkt.AttackerNetworkId,
                IsLocalAttacker: pkt.AttackerNetworkId == _avatar.NetworkId));
        }

        if (pkt.IsKilled && pkt.AttackerNetworkId == _avatar.NetworkId)
        {
            _own.Killed();
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) =>
        subscriptions.Add(tcp.On<CombatHit>(this.OnCombatHit));

    /// <inheritdoc/>
    public override void SubscribeDatagrams(DatagramSession udp, CompositeSubscription subscriptions) =>
        subscriptions.Add(udp.On<CombatHit>(this.OnCombatHit));
}
