// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Entities.Skills.S2C;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Entities;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Player.Combat;
using Carbon.Items.Definitions;
using Carbon.Progression.Skills;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>What the others do: the skills they cast, what they do with their hands and the attacks monsters announce.</summary>
internal sealed class OtherActsSession : SessionFeature
{
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly SyncedItemCatalog _items;
    private readonly SyncedSkillCatalog _skills;
    private readonly ServerClock _clock;
    private readonly SessionFeedback _feedback;
    private readonly Action<Vector2, byte> _fireworks;

    /// <summary>Initializes the feature.</summary>
    /// <param name="world">The replicated world.</param>
    /// <param name="avatar">The local avatar, whose own casts and acts are already shown.</param>
    /// <param name="items">The synced items, which say how an act is drawn.</param>
    /// <param name="skills">The synced skills.</param>
    /// <param name="clock">The server clock, for the length of an announced phase.</param>
    /// <param name="feedback">Where the effects go.</param>
    /// <param name="fireworks">Lights a firework somebody cast.</param>
    public OtherActsSession(
        ReplicatedWorld world,
        LocalAvatar avatar,
        SyncedItemCatalog items,
        SyncedSkillCatalog skills,
        ServerClock clock,
        SessionFeedback feedback,
        Action<Vector2, byte> fireworks)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _skills = skills ?? throw new ArgumentNullException(nameof(skills));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
        _fireworks = fireworks ?? throw new ArgumentNullException(nameof(fireworks));
    }

    public void OnSkillCastEvent(SkillCastEvent pkt)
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
                _world.Entities.TryGet(pkt.CasterNetworkId, out RemoteEntityState? caster))
            {
                Vector2 aim = new(pkt.AimX, pkt.AimY);
                caster.Motion.TurnTowards(aim);

                float impactDistance = 0f;
                bool silent = false;
                ActionAnimationKind kind = ActionAnimationKind.SwordSlash;
                if (AbilityInputEncoding.TryDecodePlayerProjectileCast(pkt.AbilitySlot, out byte projArch))
                {
                    kind = projArch is 2 or 6 ? ActionAnimationKind.StaffCast : ActionAnimationKind.BowShot;
                }
                else if (_skills.Current.TryGet(pkt.AbilitySlot, out SkillDefinition? skillDef) && skillDef is not null)
                {
                    kind = ActionAnimationRules.MapSkillAnimKind(skillDef.AnimArchetype);
                    // The server tells of a scroll read as of a cast; a passive is never cast.
                    silent = skillDef.IsPassive;
                    SkillSpec remoteSpec = skillDef.EvaluateRank(Math.Max((byte)1, pkt.SkillRank));
                    impactDistance = SkillVfx.ImpactDistance(caster.Motion.Position, aim, skillDef, in remoteSpec);
                    SkillVfx.Emit(
                        _feedback.Vfx,
                        caster.Motion.Position,
                        aim,
                        caster.Motion.FacingDir,
                        skillDef,
                        in remoteSpec);
                }

                caster.Swing(kind, impactDistance, silent: silent);
                _world.Entities.Changed();
            }
        }
    }

    /// <summary>Takes what another player does with their hands (ADR-135).</summary>
    public void OnPlayerActedEvent(PlayerActedEvent pkt)
    {
        lock (_world.Gate)
        {
            if (pkt.NetworkId == _avatar.NetworkId ||
                !_world.Entities.TryGet(pkt.NetworkId, out RemoteEntityState? actor))
            {
                return;
            }

            _ = _items.Rules.Items.TryGet(pkt.ItemId, out ItemArchetype? held);
            ActionAnimationKind kind = ActionAnimationRules.KindOf(pkt.Act, held);
            if (kind == ActionAnimationKind.None)
            {
                return;
            }

            actor.Motion.TurnTowards(new Vector2(pkt.AimX, pkt.AimY));
            actor.Swing(kind, itemId: pkt.ItemId);
            _world.Entities.Changed();
        }
    }

    public void OnEntityAttackPhaseEvent(EntityAttackPhaseEvent pkt)
    {
        lock (_world.Gate)
        {
            if (!_world.Entities.TryGet(pkt.NetworkId, out RemoteEntityState? attacker))
            {
                return;
            }

            if (attacker.ApplyAttackPhase(pkt, _clock.TickRate))
            {
                AttackPhaseEffects.Emit(_feedback.Vfx, pkt, attacker, _clock.TickRate);
            }

            _world.Entities.Changed();
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<SkillCastEvent>(this.OnSkillCastEvent));
        subscriptions.Add(tcp.On<PlayerActedEvent>(this.OnPlayerActedEvent));
        subscriptions.Add(tcp.On<EntityAttackPhaseEvent>(this.OnEntityAttackPhaseEvent));
    }
}
