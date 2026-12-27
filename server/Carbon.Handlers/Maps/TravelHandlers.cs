// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.Environment.S2C;
using Carbon.Contracts.Maps.Travel;
using Carbon.Contracts.Maps.Travel.C2S;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World.Admin;

namespace Carbon.Handlers.Maps;

/// <summary>Portal and waystone packets (ADR-050, ADR-126).</summary>
[PacketHandler("Carbon.Travel")]
public sealed class TravelHandlers
{
    private readonly IWorldTravelService _travel;
    private readonly ISessionTransportRegistry _transports;
    private readonly IWorldAdminService? _admin;
    private readonly IWorldVisibilityService? _visibility;

    /// <summary>Initializes a new instance of the <see cref="TravelHandlers"/> class.</summary>
    public TravelHandlers(IWorldTravelService travel, ISessionTransportRegistry transports, IWorldAdminService? admin = null, IWorldVisibilityService? visibility = null)
    {
        _travel = travel ?? throw new ArgumentNullException(nameof(travel));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
        _admin = admin;
        _visibility = visibility;
    }

    /// <summary>Opcode <c>0x30A0</c>. Requests boarding a world portal or Skyhaven airship/balloon dock (ADR-050).</summary>
    [PacketOpcode(MapOpCode.UsePortal)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleUsePortalAsync(IPacketContext<UsePortal> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        UsePortal req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);

        string targetWorldId = req.TargetWorldId ?? string.Empty;
        if (string.IsNullOrWhiteSpace(targetWorldId))
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Invalid, MapOpCode.UsePortal, ct).ConfigureAwait(false);
            return;
        }

        WorldTransferOutcome outcome = await _travel
            .SubmitPortalInteractAsync(connectionId, targetWorldId, req.PortalTileX, req.PortalTileY)
            .ConfigureAwait(false);

        if (outcome.Told)
        {
            return;
        }

        if (outcome.Status != OpStatus.Ok)
        {
            await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.UsePortal, ct).ConfigureAwait(false);
            return;
        }

        using PacketScope<WorldZoneTransferredEvent> lease = PacketFactory<WorldZoneTransferredEvent>.Acquire();
        WorldZoneTransferredEvent transfer = lease.Value;
        transfer.PlayerNetworkId = outcome.PlayerNetworkId;
        transfer.WorldId = outcome.WorldId;
        transfer.WorldKind = outcome.WorldKind;
        transfer.GeneratorKind = outcome.GeneratorKind;
        transfer.WorldSeed = outcome.WorldSeed;
        transfer.TileSize = outcome.TileSize;
        transfer.Frequency = outcome.Frequency;
        transfer.PositionX = outcome.PositionX;
        transfer.PositionY = outcome.PositionY;
        transfer.ServerTick = outcome.ServerTick;

        // The player has moved (ADR-138): their client is told also when the request's time has run out.
        await sender.ReplyAsync(transfer, CancellationToken.None).ConfigureAwait(false);
        _visibility?.RefreshPlayerVisibility(connectionId);

        if (_admin is not null)
        {
            WorldEnvironmentSnapshot env = _admin.GetEnvironmentSnapshot(outcome.WorldId);
            using PacketScope<WorldEnvironmentChangedEvent> envLease = PacketFactory<WorldEnvironmentChangedEvent>.Acquire();
            WorldEnvironmentChangedEvent envPkt = envLease.Value;
            envPkt.TimeOffsetTicks = env.TimeOffsetTicks;
            envPkt.IsTimeFrozen = env.IsTimeFrozen;
            envPkt.FrozenHour = env.FrozenHour;
            envPkt.Weather = env.Weather;
            envPkt.RainIntensity = env.RainIntensity;
            envPkt.ServerTick = env.ServerTick;
            envPkt.ActiveNightEvent = env.ActiveNightEvent;
            envPkt.NightEventPhase = env.NightEventPhase;
            envPkt.MoonPhaseOverride = env.MoonPhaseOverride;
            envPkt.ScheduleRains = env.ScheduleRains;
            await sender.ReplyAsync(envPkt, CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <summary>Opcode <c>0x30A2</c>. Lists where the waystone used can take the player, or renames it (ADR-126).</summary>
    [PacketOpcode(MapOpCode.WaystoneCommand)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleWaystoneCommandAsync(IPacketContext<WaystoneCommand> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        WaystoneCommand req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        WaystoneCommandKind kind = req.Kind;
        int tileX = req.TileX;
        int tileY = req.TileY;
        string name = req.Name ?? string.Empty;

        bool valid = kind is WaystoneCommandKind.List or WaystoneCommandKind.Rename && name.Length <= WaystoneLimits.MaxNameLength;
        WaystoneListOutcome outcome = valid
            ? await _travel.SubmitWaystoneCommandAsync(connectionId, kind, tileX, tileY, name).ConfigureAwait(false)
            : WaystoneListOutcome.Failed(OpStatus.Invalid);

        using PacketScope<ListWaystonesReply> lease = PacketFactory<ListWaystonesReply>.Acquire();
        Fill(lease.Value, outcome, tileX, tileY);
        await sender.ReplyAsync(lease.Value, ct).ConfigureAwait(false);
    }

    // A pooled packet keeps nothing from its last use: every field is set.
    private static void Fill(ListWaystonesReply packet, in WaystoneListOutcome outcome, int tileX, int tileY)
    {
        WaystoneEntry[] entries = outcome.Entries;
        ulong[] ids = new ulong[entries.Length];
        string[] names = new string[entries.Length];
        byte[] kinds = new byte[entries.Length];
        string[] worldIds = new string[entries.Length];
        int[] tileXs = new int[entries.Length];
        int[] tileYs = new int[entries.Length];
        byte[] biomes = new byte[entries.Length];
        for (int i = 0; i < entries.Length; i++)
        {
            WaystoneEntry entry = entries[i];
            ids[i] = entry.Id;
            names[i] = entry.Name;
            kinds[i] = (byte)entry.Kind;
            worldIds[i] = entry.WorldId;
            tileXs[i] = entry.TileX;
            tileYs[i] = entry.TileY;
            biomes[i] = entry.Biome;
        }

        packet.Status = outcome.Status;
        packet.TileX = tileX;
        packet.TileY = tileY;
        packet.Ids = ids;
        packet.Names = names;
        packet.Kinds = kinds;
        packet.WorldIds = worldIds;
        packet.TileXs = tileXs;
        packet.TileYs = tileYs;
        packet.Biomes = biomes;
    }
}
