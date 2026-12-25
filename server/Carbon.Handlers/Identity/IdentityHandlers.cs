// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Net;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.C2S;
using Carbon.Contracts.Identity.S2C;
using Carbon.Contracts.Social.S2C;
using Carbon.Handlers.Configuration;
using Carbon.Handlers.Internal;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Extensions;
using Nalix.Codec.Pooling;
using Nalix.Framework.Injection;
using Carbon.Abstractions.Session;

namespace Carbon.Handlers.Identity;

/// <summary>
/// Packet handlers for registration, login, logout, and character selection.
/// </summary>
[PacketHandler("Carbon.Identity")]
public sealed partial class IdentityHandlers
{
    private readonly IAuthService _authService;
    private readonly IWorldSessionGateway _world;
    private readonly ISessionTransportRegistry _transports;
    private readonly IGameConfigStore _config;
    private readonly Func<IConnectionGroupRegistry?> _groupRegistryResolver;
    private readonly bool _singleplayerLoopbackOnly;
    private readonly IConnectionRoleTracker? _roleTracker;
    private readonly ICommandDispatcher? _commandDispatcher;
    private readonly IWorldVisibilityService? _visibility;
    private readonly IPasswordChangeService? _passwords;
    private readonly Action<ulong>? _sessionSuperseded;

    /// <summary>Initializes a new instance of the <see cref="IdentityHandlers"/> class.</summary>
    /// <param name="authService">Authentication and character repository service.</param>
    /// <param name="world">World session gateway.</param>
    /// <param name="transports">Session transport registry.</param>
    /// <param name="config">Authoritative game config store.</param>
    /// <param name="groupRegistryResolver">Optional resolver for Nalix <see cref="IConnectionGroupRegistry"/>.</param>
    /// <param name="singleplayerLoopbackOnly">When <see langword="true"/>, rejects authentication packets from non-loopback addresses (ADR-064).</param>
    /// <param name="roleTracker">Optional RBAC role tracker updating session permissions on sign-in and logout (ADR-065).</param>
    /// <param name="commandDispatcher">Optional slash command dispatcher used to push <see cref="CommandTreeSync"/> upon world entry (ADR-065).</param>
    /// <param name="visibility">Optional visibility service used to re-emit nearby entity spawns after world entry.</param>
    /// <param name="passwords">Changes passwords (ADR-127); without it a change answers Unavailable.</param>
    /// <param name="sessionSuperseded">Tells and closes a connection whose hero a newer one plays (ADR-138).</param>
    public IdentityHandlers(
        IAuthService authService,
        IWorldSessionGateway world,
        ISessionTransportRegistry transports,
        IGameConfigStore config,
        Func<IConnectionGroupRegistry?>? groupRegistryResolver = null,
        bool singleplayerLoopbackOnly = false,
        IConnectionRoleTracker? roleTracker = null,
        ICommandDispatcher? commandDispatcher = null,
        IWorldVisibilityService? visibility = null,
        IPasswordChangeService? passwords = null,
        Action<ulong>? sessionSuperseded = null)
    {
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _groupRegistryResolver = groupRegistryResolver ?? (static () => InstanceManager.Instance.GetExistingInstance<IConnectionGroupRegistry>());
        _singleplayerLoopbackOnly = singleplayerLoopbackOnly;
        _roleTracker = roleTracker;
        _commandDispatcher = commandDispatcher;
        _visibility = visibility;
        _passwords = passwords;
        _sessionSuperseded = sessionSuperseded;
    }

    /// <summary>Opcode <c>0x0101</c>. Registers a new account and elevates the session upon success.</summary>
    [PacketOpcode(IdentityOpCode.Register)]
    [PacketPermission(PermissionLevel.NONE)]
    [PacketEncryption(true)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(10_000)]
    public async ValueTask HandleRegisterAsync(IPacketContext<AuthRegister> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        AuthRegister req = context.Packet;

        // Captured before the first await: the pooled context may be recycled while the hash runs (audit TS-4).
        IConnection connection = context.Connection;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        if (this.IsBlockedBySingleplayerLoopback(connection))
        {
            await SendAuthResultAsync(sender, new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty), ct).ConfigureAwait(false);
            return;
        }

        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        AuthOutcome outcome = await _authService
            .RegisterAsync(req.Username, req.Password, req.ClientProtocolVersion, connection.NetworkEndpoint?.Address, ct)
            .ConfigureAwait(false);

        await this.CompleteSignInAsync(connection, sender, connectionId, outcome, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x0102</c>. Authenticates an existing account and elevates the session upon success.</summary>
    [PacketOpcode(IdentityOpCode.Login)]
    [PacketPermission(PermissionLevel.NONE)]
    [PacketEncryption(true)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(10_000)]
    public async ValueTask HandleLoginAsync(IPacketContext<AuthLogin> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        AuthLogin req = context.Packet;

        // Captured before the first await: the pooled context may be recycled while the hash runs (audit TS-4).
        IConnection connection = context.Connection;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        if (this.IsBlockedBySingleplayerLoopback(connection))
        {
            await SendAuthResultAsync(sender, new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty), ct).ConfigureAwait(false);
            return;
        }

        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        AuthOutcome outcome = await _authService
            .LoginAsync(req.Username, req.Password, req.ClientProtocolVersion, connection.NetworkEndpoint?.Address, ct)
            .ConfigureAwait(false);

        await this.CompleteSignInAsync(connection, sender, connectionId, outcome, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x0103</c>. Streams all characters belonging to the signed-in account.</summary>
    [PacketOpcode(IdentityOpCode.CharacterListRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(10_000)]
    public async ValueTask HandleCharacterListAsync(IPacketContext<CharacterListRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while the store runs (audit TS-4).
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        if (context.Connection.TryGetAccountId(out Guid accountId))
        {
            IReadOnlyList<CharacterRecord> characters = await _authService
                .ListCharactersAsync(accountId, ct)
                .ConfigureAwait(false);

            for (int i = 0; i < characters.Count; i++)
            {
                CharacterRecord c = _world.TryGetPendingCharacterSnapshot(characters[i].Id, out CharacterRecord? latest) && latest is not null
                    ? latest
                    : characters[i];
                using PacketScope<CharacterSummary> lease = PacketFactory<CharacterSummary>.Acquire();
                CharacterSummary item = lease.Value;
                item.IsEndOfStream = false;
                item.IsTerminator = false;
                item.CharacterId = c.Id;
                item.Name = c.Name;
                item.Power = c.Power;
                item.ZoneTier = _world.GetZoneTier(c.PositionX, c.PositionY);
                item.PositionX = c.PositionX;
                item.PositionY = c.PositionY;
                item.RaceId = c.Look.RaceId;
                item.BodyType = c.Look.BodyType;
                item.AppearanceOptions = c.Look.ToOptionArray(item.AppearanceOptions);
                item.ClassId = (byte)c.Class;
                item.Traits = c.Flags;
                await sender.ReplyAsync(item, ct).ConfigureAwait(false);
            }
        }

        using PacketScope<CharacterSummary> termLease = PacketFactory<CharacterSummary>.Acquire();
        CharacterSummary terminator = termLease.Value;
        terminator.IsEndOfStream = true;
        terminator.IsTerminator = true;
        terminator.CharacterId = Guid.Empty;
        terminator.Name = string.Empty;
        await sender.ReplyAsync(terminator, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x0104</c>. Creates a new character starting near the world origin spawn.</summary>
    [PacketOpcode(IdentityOpCode.CharacterCreate)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(10_000)]
    public async ValueTask HandleCharacterCreateAsync(IPacketContext<CharacterCreate> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while the store runs (audit TS-4).
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        string characterName = context.Packet.CharacterName;
        CharacterCreate request = context.Packet;
        bool lookFits = CharacterLook.TryCreate(request.RaceId, request.BodyType, request.AppearanceOptions, out CharacterLook look);
        if (!context.Connection.TryGetAccountId(out Guid accountId))
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Forbidden, IdentityOpCode.CharacterCreate, ct).ConfigureAwait(false);
            return;
        }

        if (!lookFits)
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Invalid, IdentityOpCode.CharacterCreate, ct).ConfigureAwait(false);
            return;
        }

        Vector2 spawn = _world.DefaultSpawnWorldPosition;
        CharacterCreateOutcome result = await _authService
            .CreateCharacterAsync(
                accountId,
                characterName,
                look,
                spawn.X,
                spawn.Y,
                ct)
            .ConfigureAwait(false);

        OpStatus status = result.Succeeded
            ? OpStatus.Ok
            : result.FailureReason switch
            {
                "invalid_name" or "invalid_look" => OpStatus.Invalid,
                "character_limit_reached" => OpStatus.Forbidden,
                _ => OpStatus.Conflict,
            };

        await PacketReplies.SendMutationAsync(sender, status, IdentityOpCode.CharacterCreate, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x0105</c>. Spawns an owned character into the authoritative world simulation.</summary>
    [PacketOpcode(IdentityOpCode.CharacterSelect)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(10_000)]
    public async ValueTask HandleCharacterSelectAsync(IPacketContext<CharacterSelect> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while the store runs (audit TS-4).
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        Guid characterId = context.Packet.CharacterId;
        bool hasLook = context.Packet.HasLook;
        ushort raceId = context.Packet.RaceId;
        byte bodyType = context.Packet.BodyType;
        byte[]? lookOptions = hasLook ? [.. context.Packet.AppearanceOptions] : null;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        if (!context.Connection.TryGetAccountId(out Guid accountId))
        {
            await SendEnterWorldAsync(sender, new EnterWorldOutcome(OpStatus.Forbidden, 0, 0, 0, 0, 0, 0, 0, 0, 0), ct).ConfigureAwait(false);
            return;
        }

        CharacterLook? look = hasLook && CharacterLook.TryCreate(raceId, bodyType, lookOptions, out CharacterLook desired)
            ? desired
            : null;
        CharacterRecord? owned;
        EnterWorldOutcome enter;

        // The row is read again when a save lands between reading it and entering.
        for (int attempt = 0; ; attempt++)
        {
            long saveStamp = _world.GetCharacterSaveStamp(characterId);
            owned = await _authService
                .FindOwnedCharacterAsync(accountId, characterId, ct)
                .ConfigureAwait(false);

            if (owned is null)
            {
                await SendEnterWorldAsync(sender, new EnterWorldOutcome(OpStatus.NotFound, 0, 0, 0, 0, 0, 0, 0, 0, 0), ct).ConfigureAwait(false);
                return;
            }

            enter = _world.TryEnterWorld(connectionId, owned, look, saveStamp);
            foreach (ulong older in enter.EndedConnections)
            {
                _sessionSuperseded?.Invoke(older);
            }

            if (enter.Status != OpStatus.Conflict || attempt == 2)
            {
                break;
            }
        }

        // The connection may have closed while the row was read: its clean-up has then run and found nobody.
        if (enter.Status == OpStatus.Ok && _transports.IsStreamClosed(connectionId))
        {
            _ = _world.LeaveWorld(connectionId);
            return;
        }

        await SendEnterWorldAsync(sender, enter, ct).ConfigureAwait(false);
        if (enter.Status == OpStatus.Ok)
        {
            _visibility?.RefreshPlayerVisibility(connectionId);
        }
        if (enter.Status == OpStatus.Ok &&
            _commandDispatcher is not null &&
            _roleTracker is not null &&
            _roleTracker.TryGetCaller(connectionId, owned.Name, out CommandCaller? caller) &&
            caller is not null)
        {
            await SendCommandTreeAsync(sender, _commandDispatcher.BuildCommandTree(caller), ct).ConfigureAwait(false);
        }
    }

    /// <summary>Opcode <c>0x0106</c>. Logs out, removes world session, and clears connection identity.</summary>
    [PacketOpcode(IdentityOpCode.Logout)]
    [PacketPermission(PermissionLevel.USER)]
    public async ValueTask HandleLogoutAsync(IPacketContext<AuthLogout> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled once we suspend (audit TS-4).
        IConnection connection = context.Connection;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        _transports.DisconnectPairedDatagram(connectionId);
        _ = _world.LeaveWorld(connectionId);
        _roleTracker?.ClearSession(connectionId);
        _commandDispatcher?.ClearConnection(connectionId);
        connection.ClearAccountId();
        connection.Level = PermissionLevel.NONE;

        if (_groupRegistryResolver() is { } groups)
        {
            await groups.RemoveFromGroupAsync(ConnectionGroupNames.Authenticated, connection, ct).ConfigureAwait(false);
        }

        await PacketReplies.SendMutationAsync(sender, OpStatus.Ok, IdentityOpCode.Logout, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x010A</c>. Probes whether a unified profile name is available, registered, or online (ADR-075).</summary>
    [PacketOpcode(IdentityOpCode.ProfileStatusRequest)]
    [PacketPermission(PermissionLevel.NONE)]
    [PacketEncryption(true)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleProfileStatusAsync(IPacketContext<ProfileStatusRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while persistence runs (audit TS-4).
        IConnection connection = context.Connection;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        string profileName = context.Packet.ProfileName;
        ushort protocolVersion = context.Packet.ClientProtocolVersion;
        if (this.IsBlockedBySingleplayerLoopback(connection))
        {
            await this.SendProfileStatusReplyAsync(sender, ProfileAvailability.Locked, ct).ConfigureAwait(false);
            return;
        }

        ProfileAvailability availability = await _authService
            .CheckProfileStatusAsync(profileName, protocolVersion, connection.NetworkEndpoint?.Address, _world.IsAccountOnline, ct)
            .ConfigureAwait(false);

        await this.SendProfileStatusReplyAsync(sender, availability, ct).ConfigureAwait(false);
    }

    private async ValueTask CompleteSignInAsync(
        IConnection connection,
        IPacketSender sender,
        ulong connectionId,
        AuthOutcome outcome,
        CancellationToken ct)
    {
        if (outcome.Status == AuthStatus.Ok)
        {
            if (connection.TryGetAccountId(out _))
            {
                _ = _world.LeaveWorld(connectionId);
            }

            connection.SetAccountId(outcome.AccountId);
            if (_roleTracker is not null)
            {
                CompiledRole effectiveRole = _roleTracker.RegisterSession(
                    connectionId,
                    outcome.AccountId,
                    outcome.Username,
                    outcome.RoleId);
                connection.Level = effectiveRole.TransportLevel;
            }
            else
            {
                connection.Level = PermissionLevel.USER;
            }

            await this.AddAuthenticatedGroupMemberAsync(connection, ct).ConfigureAwait(false);
        }

        await SendAuthResultAsync(sender, outcome, ct).ConfigureAwait(false);
        if (outcome.Status == AuthStatus.Ok)
        {
            await ConfigHandlers.SendManifestAsync(_config, sender, ct).ConfigureAwait(false);
            if (_config is Carbon.Abstractions.Modding.IServerModAssetStore assetStore)
            {
                await ConfigHandlers.SendAssetManifestAsync(assetStore, sender, ct).ConfigureAwait(false);
            }
        }
    }

    private bool IsBlockedBySingleplayerLoopback(IConnection connection) =>
        _singleplayerLoopbackOnly && !IsLoopbackAddress(connection.NetworkEndpoint?.Address);

    internal static bool IsLoopbackAddress(string? rawAddress)
    {
        if (string.IsNullOrWhiteSpace(rawAddress))
        {
            return false;
        }

        ReadOnlySpan<char> trimmed = rawAddress.AsSpan().Trim();
        if (trimmed.Equals("localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (trimmed.Length > 2 && trimmed[0] == '[' && trimmed[^1] == ']')
        {
            trimmed = trimmed[1..^1];
        }

        int zoneIndex = trimmed.IndexOf('%');
        if (zoneIndex > 0)
        {
            trimmed = trimmed[..zoneIndex];
        }

        return IPAddress.TryParse(trimmed, out IPAddress? ip) && IPAddress.IsLoopback(ip);
    }

    private ValueTask AddAuthenticatedGroupMemberAsync(IConnection connection, CancellationToken ct) =>
        _groupRegistryResolver() is { } groups
            ? new ValueTask(groups.AddToGroupAsync(ConnectionGroupNames.Authenticated, connection, ct))
            : ValueTask.CompletedTask;

    private ValueTask SendProfileStatusReplyAsync(IPacketSender sender, ProfileAvailability availability, CancellationToken ct)
    {
        PacketScope<ProfileStatusReply> lease = PacketFactory<ProfileStatusReply>.Acquire();
        try
        {
            ProfileStatusReply reply = lease.Value;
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

    private static ValueTask SendAuthResultAsync(IPacketSender sender, AuthOutcome outcome, CancellationToken ct)
    {
        PacketScope<AuthResult> lease = PacketFactory<AuthResult>.Acquire();
        try
        {
            AuthResult reply = lease.Value;
            reply.Status = outcome.Status;
            reply.AccountId = outcome.AccountId;
            return sender.ReplyAsync(reply, ct).DisposeOnCompletionAsync(lease);
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    private static ValueTask SendEnterWorldAsync(IPacketSender sender, EnterWorldOutcome result, CancellationToken ct)
    {
        PacketScope<CharacterEnterWorld> lease = PacketFactory<CharacterEnterWorld>.Acquire();
        try
        {
            CharacterEnterWorld reply = lease.Value;
            reply.Status = result.Status;
            reply.PlayerNetworkId = result.PlayerNetworkId;
            reply.WorldSeed = result.WorldSeed;
            reply.TileSize = result.TileSize;
            reply.Frequency = result.Frequency;
            reply.PositionX = result.PositionX;
            reply.PositionY = result.PositionY;
            reply.ServerTick = result.ServerTick;
            reply.TickRate = result.TickRate;
            reply.RaceId = result.Look.RaceId;
            reply.BodyType = result.Look.BodyType;
            reply.AppearanceOptions = result.Look.ToOptionArray(reply.AppearanceOptions);
            reply.SelectedHotbarSlot = result.SelectedHotbarSlot;
            reply.Power = result.Power;
            reply.Potential = result.Potential;
            reply.CurrentHealth = result.CurrentHealth;
            reply.MaxHealth = result.MaxHealth;
            reply.CurrentMana = result.CurrentMana;
            reply.MaxMana = result.MaxMana;
            reply.CurrentStamina = result.CurrentStamina;
            reply.MaxStamina = result.MaxStamina;
            reply.Defense = result.Defense;
            reply.ClassId = result.ClassId;
            reply.Traits = result.Traits;
            reply.UnlockedSkillMask = result.UnlockedSkillMask;
            reply.ProgressionBlob = result.ProgressionBlob is { Length: > 0 } blob ? blob : ReadOnlyMemory<byte>.Empty;
            reply.WorldId = result.WorldId;
            reply.WorldKind = result.WorldKind;
            reply.GeneratorKind = result.GeneratorKind;
            return sender.ReplyAsync(reply, ct).DisposeOnCompletionAsync(lease);
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    private static ValueTask SendCommandTreeAsync(IPacketSender sender, string[] entries, CancellationToken ct)
    {
        PacketScope<CommandTreeSync> lease = PacketFactory<CommandTreeSync>.Acquire();
        try
        {
            CommandTreeSync pkt = lease.Value;
            pkt.Entries = entries;
            return sender.ReplyAsync(pkt, ct).DisposeOnCompletionAsync(lease);
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }
}
