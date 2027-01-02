// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Social;
using Carbon.App.Networking.Core;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Maps.Worlds;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;

namespace Carbon.App.Networking.Player;

/// <summary>Whether the local hero is off their feet or held still, and the predicted body of one who flies (ADR-078).</summary>
internal sealed class FlightBody
{
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly LocalPlayerState _local;
    private readonly IDeathSession _death;
    private readonly IGuildWarSession _guildWars;

    /// <summary>Initializes the body.</summary>
    /// <param name="world">The replicated world.</param>
    /// <param name="avatar">The local avatar.</param>
    /// <param name="local">The local player's stats.</param>
    /// <param name="death">Whether the player is dead, or looks on.</param>
    /// <param name="guildWars">The war the player fights in.</param>
    public FlightBody(ReplicatedWorld world, LocalAvatar avatar, LocalPlayerState local, IDeathSession death, IGuildWarSession guildWars)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _death = death ?? throw new ArgumentNullException(nameof(death));
        _guildWars = guildWars ?? throw new ArgumentNullException(nameof(guildWars));
    }

    /// <summary>Gets whether the player only looks on: flying, with nothing to spend and nothing to slow them.</summary>
    public bool IsLookingOn => _death.IsLookingOn;

    /// <summary>Gets whether the hero flies, in Creative Mode or looking on.</summary>
    public bool IsFlying => _local.Growth.IsCreativeFlying || _death.IsLookingOn;

    /// <summary>Gets whether the hero is down.</summary>
    public bool IsDown => _death.IsDown;

    /// <summary>
    /// Gets whether a guild war holds the hero still, as the server does every fighter on the warfield in the war camp and
    /// after the last horn. They stand: this is not <see cref="IsDown"/>.
    /// </summary>
    public bool IsHeldByWar =>
        string.Equals(_world.Id, WorldGeneratorKinds.Warfield, StringComparison.Ordinal) &&
        _guildWars.Current is { SignedUp: true, Phase: GuildWarPhase.Deploying or GuildWarPhase.Ended };

    /// <summary>Gets whether the hero is down or flies, and so takes neither saddle nor helm.</summary>
    public bool IsDownOrFlying => _death.IsDown || this.IsFlying;

    /// <summary>Gives the predicted player the collider and height of flying or walking. Called under the world lock.</summary>
    public void SyncPhysicsLocked()
    {
        if (_world.Simulation is null || !_world.Simulation.Entities.IsAlive(_avatar.Entity))
        {
            return;
        }

        EntityRegistry entities = _world.Simulation.Entities;
        bool flying = this.IsFlying;
        if (entities.HasCollider(_avatar.Entity))
        {
            entities.SetCollider(_avatar.Entity, CreativeBody.ColliderFor(entities.GetCollider(_avatar.Entity), flying));
        }

        JumpComponent jump = entities.TryGetComponent(_avatar.Entity, out JumpComponent existing) ? existing : default;
        if (CreativeBody.TryAdjustJump(ref jump, flying))
        {
            entities.SetComponent(_avatar.Entity, in jump);
        }
    }
}
