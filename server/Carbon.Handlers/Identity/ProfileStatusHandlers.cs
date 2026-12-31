// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.World;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.Profiles;
using Carbon.Contracts.Identity.Profiles.C2S;
using Carbon.Contracts.Identity.Profiles.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Extensions;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Identity;

/// <summary>The packet handler that says, before anyone signs in, whether a name is free (ADR-075).</summary>
[PacketHandler("Carbon.Identity.ProfileStatus")]
public sealed class ProfileStatusHandlers
{
    private readonly IAccountRegistration _registration;
    private readonly IWorldSessionGateway _world;
    private readonly IWorldDoor _door;
    private readonly Func<Guid, bool> _isAccountOnline;

    /// <summary>Initializes a new instance of the <see cref="ProfileStatusHandlers"/> class.</summary>
    /// <param name="registration">Knows the names.</param>
    /// <param name="world">The world's terrain and who is in it.</param>
    /// <param name="door">Which addresses may ask.</param>
    public ProfileStatusHandlers(IAccountRegistration registration, IWorldSessionGateway world, IWorldDoor door)
    {
        _registration = registration ?? throw new ArgumentNullException(nameof(registration));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _door = door ?? throw new ArgumentNullException(nameof(door));
        _isAccountOnline = _world.IsAccountOnline;
    }

    /// <summary>Opcode <c>0x2060</c>. Probes whether a unified profile name is available, registered, or online (ADR-075).</summary>
    [PacketOpcode(IdentityOpCode.CheckProfileStatus)]
    [PacketPermission(PermissionLevel.NONE)]
    [PacketEncryption(true)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleCheckProfileStatusAsync(IPacketContext<CheckProfileStatus> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while persistence runs (audit TS-4).
        IConnection connection = context.Connection;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        string profileName = context.Packet.ProfileName;
        ushort protocolVersion = context.Packet.ClientProtocolVersion;
        if (!_door.Admits(connection.NetworkEndpoint?.Address))
        {
            await this.SendCheckProfileStatusReplyAsync(sender, ProfileAvailability.Locked, ct).ConfigureAwait(false);
            return;
        }

        ProfileAvailability availability = await _registration
            .CheckProfileStatusAsync(profileName, protocolVersion, connection.NetworkEndpoint?.Address, _isAccountOnline, ct)
            .ConfigureAwait(false);

        await this.SendCheckProfileStatusReplyAsync(sender, availability, ct).ConfigureAwait(false);
    }

    private ValueTask SendCheckProfileStatusReplyAsync(IPacketSender sender, ProfileAvailability availability, CancellationToken ct)
    {
        PacketScope<CheckProfileStatusReply> lease = PacketFactory<CheckProfileStatusReply>.Acquire();
        try
        {
            CheckProfileStatusReply reply = lease.Value;
            Vector2 spawn = _world.DefaultSpawnWorldPosition;
            reply.Availability = availability;
            reply.WorldSeed = _world.WorldSeed;
            reply.TileSize = _world.TileSize;
            reply.Frequency = _world.Frequency;
            reply.SpawnX = spawn.X;
            reply.SpawnY = spawn.Y;
            return sender.ReplyAsync(reply, ct).DisposeOnCompletionAsync(lease);
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }
}
