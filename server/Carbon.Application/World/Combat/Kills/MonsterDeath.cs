// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Combat.Damage;
using Carbon.Application.World.Players;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat.Kills;

/// <summary>
/// The one door for a hurt and for a dead monster. A blow comes through <see cref="OnHurt"/>, a damage pulse through
/// <see cref="OnPulse"/>, and every death goes through <see cref="Die(Entity)"/> or <see cref="DieUnpaid"/>, whatever
/// killed the monster: a blow, a shot, a pulse, a trap, lightning. What is only taken away (despawn, taming, the end of a
/// hunt) does not die and does not come here. Call under the world lock.
/// </summary>
internal sealed class MonsterDeath
{
    private readonly WorldSimulation _simulation;
    private readonly RecentHurters _hurters;
    private readonly KillClaims _claims;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly HitPay _hitPay;
    private readonly KillPay _killPay;

    /// <summary>Initializes a new instance of the <see cref="MonsterDeath"/> class.</summary>
    public MonsterDeath(
        WorldSimulation simulation,
        RecentHurters hurters,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        KillClaims claims,
        HitPay hitPay,
        KillPay killPay)
    {
        _simulation = simulation;
        _hurters = hurters;
        _actorsByNetworkId = actorsByNetworkId;
        _claims = claims;
        _hitPay = hitPay;
        _killPay = killPay;
    }

    /// <summary>A hit that took health: notes who hurt the monster and pays what the hit itself earns.</summary>
    public void OnHurt(PlayerState attacker, ulong monsterNetworkId, float effectiveDamage, bool isKilled)
    {
        _hurters.Note(attacker, monsterNetworkId);
        _hitPay.Pay(attacker, monsterNetworkId, effectiveDamage, isKilled);
    }

    /// <summary>A damage pulse of <paramref name="caster"/> that took health.</summary>
    public void OnPulse(PlayerState caster, ulong monsterNetworkId, float damage, bool isKilled)
    {
        _hurters.Note(caster, monsterNetworkId);

        // The event boss counts a pulse's damage apart: it is no blow, and the pet hears nothing of it (ADR-102).
        if (!_claims.TryTakePulse(caster, monsterNetworkId, damage))
        {
            _hitPay.Pay(caster, monsterNetworkId, damage, isKilled);
        }
    }

    /// <summary>
    /// The monster dies and leaves the world. The death always counts: a claimed monster is told to its owner and a dead
    /// warden frees its chest. Loot, experience and credit go to the last player who hurt it and is still in this world;
    /// with nobody to credit nothing drops and nothing is paid (ADR-091). Dying twice is nothing.
    /// </summary>
    public void Die(Entity monster) => this.Die(monster, pays: true);

    /// <summary>A death that pays nobody, whoever hurt the monster before: lightning (ADR-091 D4).</summary>
    public void DieUnpaid(Entity monster) => this.Die(monster, pays: false);

    private void Die(Entity monster, bool pays)
    {
        if (!_simulation.Entities.IsAlive(monster) || !_simulation.TryGetNetworkIdentity(monster, out NetworkIdentity identity))
        {
            return;
        }

        Vector2 position = _simulation.Entities.HasTransform(monster) ? _simulation.Entities.GetTransform(monster).Position : default;

        if (!_claims.TryTakeKill(identity.NetworkId))
        {
            this.Settle(monster, identity.NetworkId, position, pays);
        }

        _simulation.DespawnEntity(monster);
    }

    private void Settle(Entity monster, ulong networkId, Vector2 position, bool pays)
    {
        if (_claims.TryTakeArenaKill(position))
        {
            _ = _actorsByNetworkId.Remove(networkId);
            return;
        }

        if (!_actorsByNetworkId.Remove(networkId, out NpcActorProfile meta))
        {
            return;
        }

        _claims.Died(in meta);
        if (pays && !_claims.PaysNoKill(in meta) && _hurters.Credited(monster) is { } credited)
        {
            _killPay.Pay(credited, networkId, in meta, position);
        }
    }
}
