// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Session;

namespace Carbon.Desktop.Networking.Player;

/// <summary>The request for creative flight: taken up at once on this side, then asked of the server.</summary>
/// <param name="world">The world lock and what stands in it.</param>
/// <param name="avatar">Whether a world is entered.</param>
/// <param name="local">Whether the hero may fly.</param>
/// <param name="locomotion">The body that takes off or lands.</param>
/// <param name="connection">The link the request goes over.</param>
/// <param name="commands">The sender of the request.</param>
internal sealed class CreativeFlightRequest(
    ReplicatedWorld world, LocalAvatar avatar, LocalPlayerState local, LocomotionSession locomotion, ServerConnection connection,
    GameplayCommandSender commands)
{
    private readonly ReplicatedWorld _world = world ?? throw new ArgumentNullException(nameof(world));
    private readonly LocalAvatar _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
    private readonly LocalPlayerState _local = local ?? throw new ArgumentNullException(nameof(local));
    private readonly LocomotionSession _locomotion = locomotion ?? throw new ArgumentNullException(nameof(locomotion));
    private readonly ServerConnection _connection = connection ?? throw new ArgumentNullException(nameof(connection));
    private readonly GameplayCommandSender _commands = commands ?? throw new ArgumentNullException(nameof(commands));

    /// <summary>Takes off or lands, when the hero may.</summary>
    public bool TrySet(bool isFlying)
    {
        if (!_avatar.IsReady || _connection.Tcp is not { IsConnected: true })
        {
            return false;
        }

        lock (_world.Gate)
        {
            if (!_local.Growth.IsCreative)
            {
                return false;
            }

            _local.Growth.SetCreativeFlightOptimistic(isFlying);
            _locomotion.SyncCreativePhysicsLocked();
        }

        _ = _commands.SendCreativeFlightRequestAsync(isFlying);
        return true;
    }
}
