// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Identity.Characters.C2S;
using Carbon.Contracts.Identity.Characters.S2C;
using Carbon.Contracts.Social.Commands.S2C;
using Carbon.Handlers.Internal;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Extensions;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Identity;

/// <summary>Packet handlers for the characters of a signed-in account: list, create and enter the world with one.</summary>
[PacketHandler("Carbon.Identity.Characters")]
public sealed class CharacterHandlers
{
    private readonly IAccountCharacters _characters;
    private readonly IWorldSessionGateway _world;
    private readonly ISessionTransportRegistry _transports;
    private readonly IConnectionRoleTracker? _roleTracker;
    private readonly ICommandDispatcher? _commandDispatcher;
    private readonly IWorldVisibilityService _visibility;
    private readonly Action<ulong> _sessionSuperseded;

    /// <summary>Initializes a new instance of the <see cref="CharacterHandlers"/> class.</summary>
    /// <param name="characters">The characters of an account.</param>
    /// <param name="world">World session gateway.</param>
    /// <param name="transports">Session transport registry.</param>
    /// <param name="roleTracker">Who the session's commands are for (ADR-065); <see langword="null"/> where the host has none.</param>
    /// <param name="commandDispatcher">Builds the <see cref="CommandTreeChangedEvent"/> sent upon world entry; <see langword="null"/> where the host has none.</param>
    /// <param name="visibility">Sends the nearby entity spawns again after world entry.</param>
    /// <param name="sessionSuperseded">Tells and closes a connection whose hero a newer one plays (ADR-138).</param>
    public CharacterHandlers(
        IAccountCharacters characters,
        IWorldSessionGateway world,
        ISessionTransportRegistry transports,
        IConnectionRoleTracker? roleTracker,
        ICommandDispatcher? commandDispatcher,
        IWorldVisibilityService visibility,
        Action<ulong> sessionSuperseded)
    {
        _characters = characters ?? throw new ArgumentNullException(nameof(characters));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
        _roleTracker = roleTracker;
        _commandDispatcher = commandDispatcher;
        _visibility = visibility ?? throw new ArgumentNullException(nameof(visibility));
        _sessionSuperseded = sessionSuperseded ?? throw new ArgumentNullException(nameof(sessionSuperseded));
    }

    /// <summary>Opcode <c>0x2080</c>. Streams all characters belonging to the signed-in account.</summary>
    [PacketOpcode(IdentityOpCode.ListCharacters)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(10_000)]
    public async ValueTask HandleListCharactersAsync(IPacketContext<ListCharacters> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while the store runs (audit TS-4).
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        if (context.Connection.TryGetAccountId(out Guid accountId))
        {
            IReadOnlyList<CharacterRecord> characters = await _characters
                .ListCharactersAsync(accountId, ct)
                .ConfigureAwait(false);

            CharacterRecord[] heroes = new CharacterRecord[characters.Count];
            for (int i = 0; i < heroes.Length; i++)
            {
                heroes[i] = _world.TryGetPendingCharacterSnapshot(characters[i].Id, out CharacterRecord? latest) && latest is not null
                    ? latest
                    : characters[i];
            }

            Array.Sort(heroes, HeroOrder.LastPlayedFirst);
            foreach (CharacterRecord c in heroes)
            {
                using PacketScope<ListCharactersReply> lease = PacketFactory<ListCharactersReply>.Acquire();
                ListCharactersReply item = lease.Value;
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
                item.ClassId = c.Class;
                item.Traits = c.Flags;
                await sender.ReplyAsync(item, ct).ConfigureAwait(false);
            }
        }

        using PacketScope<ListCharactersReply> termLease = PacketFactory<ListCharactersReply>.Acquire();
        ListCharactersReply terminator = termLease.Value;
        terminator.IsEndOfStream = true;
        terminator.IsTerminator = true;
        terminator.CharacterId = Guid.Empty;
        terminator.Name = string.Empty;
        await sender.ReplyAsync(terminator, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x2082</c>. Creates a new character starting near the world origin spawn.</summary>
    [PacketOpcode(IdentityOpCode.CreateCharacter)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(10_000)]
    public async ValueTask HandleCreateCharacterAsync(IPacketContext<CreateCharacter> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while the store runs (audit TS-4).
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        string characterName = context.Packet.CharacterName;
        CreateCharacter request = context.Packet;
        bool lookFits = CharacterLook.TryCreate(request.RaceId, request.BodyType, request.AppearanceOptions, out CharacterLook look);
        if (!context.Connection.TryGetAccountId(out Guid accountId))
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Forbidden, IdentityOpCode.CreateCharacter, ct).ConfigureAwait(false);
            return;
        }

        if (!lookFits)
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Invalid, IdentityOpCode.CreateCharacter, ct).ConfigureAwait(false);
            return;
        }

        Vector2 spawn = _world.DefaultSpawnWorldPosition;
        CharacterCreateOutcome result = await _characters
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

        await PacketReplies.SendMutationAsync(sender, status, IdentityOpCode.CreateCharacter, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x2084</c>. Spawns an owned character into the authoritative world simulation.</summary>
    [PacketOpcode(IdentityOpCode.SelectCharacter)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(10_000)]
    public async ValueTask HandleSelectCharacterAsync(IPacketContext<SelectCharacter> context)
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
            owned = await _characters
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
                _sessionSuperseded(older);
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
            _visibility.RefreshPlayerVisibility(connectionId);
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

    /// <summary>Opcode <c>0x2086</c>. Takes the hero out of the world so that the owner can play another (ADR-204 D3).</summary>
    [PacketOpcode(IdentityOpCode.LeaveHero)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(10_000)]
    public async ValueTask HandleLeaveHeroAsync(IPacketContext<LeaveHero> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        OpStatus status = _world.LeaveForAnotherHero(_transports.ResolveLogicalConnectionId(context.Connection));
        await PacketReplies.SendMutationAsync(sender, status, IdentityOpCode.LeaveHero, ct).ConfigureAwait(false);
    }

    private static ValueTask SendEnterWorldAsync(IPacketSender sender, EnterWorldOutcome result, CancellationToken ct)
    {
        PacketScope<SelectCharacterReply> lease = PacketFactory<SelectCharacterReply>.Acquire();
        try
        {
            SelectCharacterReply reply = lease.Value;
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
            reply.ClassId = (HeroArchetypeClass)result.ClassId;
            reply.Traits = result.Traits;
            reply.UnlockedSkillMask = result.UnlockedSkillMask;
            reply.ProgressionBlob = result.ProgressionBlob is { Length: > 0 } blob ? blob : ReadOnlyMemory<byte>.Empty;
            reply.WorldId = result.WorldId;
            reply.WorldKind = result.WorldKind;
            reply.GeneratorKind = result.GeneratorKind;
            reply.OwnerId = result.OwnerId;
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
        PacketScope<CommandTreeChangedEvent> lease = PacketFactory<CommandTreeChangedEvent>.Acquire();
        try
        {
            CommandTreeChangedEvent pkt = lease.Value;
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
