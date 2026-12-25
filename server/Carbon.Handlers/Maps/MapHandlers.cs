// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.C2S;
using Carbon.Contracts.Maps.S2C;
using Carbon.Handlers.Internal;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Networking;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Objects;
using Nalix.Framework.Memory.Pools;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World.Admin;

namespace Carbon.Handlers.Maps;

/// <summary>
/// Packet handlers for chunk delta streaming, harvesting, and construction.
/// </summary>
[PacketHandler("Carbon.Maps")]
public sealed partial class MapHandlers
{
    private readonly IWorldMapService _world;
    private readonly ISessionTransportRegistry _transports;
    private readonly IWorldAdminService? _admin;
    private readonly IWorldVisibilityService? _visibility;
    private readonly TypedObjectPool<ChunkDeltaColumns> _chunkColumns;

    /// <summary>Initializes a new instance of the <see cref="MapHandlers"/> class.</summary>
    /// <param name="world">World map service.</param>
    /// <param name="transports">Session transport registry.</param>
    /// <param name="admin">Optional world admin service used to push destination environment state on portal transfer.</param>
    /// <param name="visibility">Optional visibility service used to re-emit nearby entity spawns after zone transfer.</param>
    public MapHandlers(
        IWorldMapService world,
        ISessionTransportRegistry transports,
        IWorldAdminService? admin = null,
        IWorldVisibilityService? visibility = null)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
        _admin = admin;
        _visibility = visibility;
        _chunkColumns = ObjectPool.Default.CreateTypedPool<ChunkDeltaColumns>();
    }

    /// <summary>Opcode <c>0x1102</c>. Streams chunk delta state when newer than the client's cached revision.</summary>
    [PacketOpcode(MapOpCode.ChunkRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(120, 120)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleChunkRequestAsync(IPacketContext<MapChunkRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while it is suspended (audit TS-4).
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        MapChunkRequest req = context.Packet;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        int chunkX = req.ChunkX;
        int chunkY = req.ChunkY;
        uint knownRevision = req.KnownRevision;

        ChunkDeltaColumns columns = _chunkColumns.Get();
        try
        {
            using PacketScope<MapChunkDelta> lease = PacketFactory<MapChunkDelta>.Acquire();
            if (_world.TryPopulateChunkDeltaPacket(connectionId, chunkX, chunkY, knownRevision, lease.Value, isEndOfStream: false, columns))
            {
                try
                {
                    await sender.ReplyAsync(lease.Value, ct).ConfigureAwait(false);
                }
                finally
                {
                    ChunkDeltaColumns.ClearPacket(lease.Value);
                }
            }
        }
        finally
        {
            _chunkColumns.Return(columns);
        }

        // ADR-103: the plots of the chunk follow its delta, so a player who arrives later sees the crops.
        for (int start = 0; ; start += FarmPlotSync.MaxPlots)
        {
            using PacketScope<FarmPlotSync> plots = PacketFactory<FarmPlotSync>.Acquire();
            if (!_world.TryPopulateFarmPlotSync(connectionId, chunkX, chunkY, start, plots.Value))
            {
                break;
            }

            await sender.SendAsync(plots.Value, ct).ConfigureAwait(false);
        }

        using PacketScope<MapChunkDelta> termLease = PacketFactory<MapChunkDelta>.Acquire();
        MapChunkDelta terminator = termLease.Value;
        terminator.IsEndOfStream = true;
        terminator.IsTerminator = true;
        terminator.ChunkX = chunkX;
        terminator.ChunkY = chunkY;
        await sender.ReplyAsync(terminator, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x110D</c>. Plants, waters, harvests or clears a farm plot (ADR-103).</summary>
    [PacketOpcode(MapOpCode.FarmAction)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleFarmActionAsync(IPacketContext<FarmAction> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.FarmAction, (connId, req) =>
            _world.SubmitFarmActionAsync(connId, req.Action, req.TileX, req.TileY));

    /// <summary>Opcode <c>0x1103</c>. Applies tool-tiered harvesting damage to a natural prop within range.</summary>
    [PacketOpcode(MapOpCode.PropHarvest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandlePropHarvestAsync(IPacketContext<MapPropHarvest> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.PropHarvest, (connId, req) =>
            _world.SubmitHarvestPropAsync(connId, req.TileX, req.TileY));

    /// <summary>Opcode <c>0x1104</c>. Places a player structure blueprint on a valid tile within range (requires owning a matching kit).</summary>
    [PacketOpcode(MapOpCode.StructurePlace)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public async ValueTask HandleStructurePlaceAsync(IPacketContext<MapStructurePlace> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        MapStructurePlace req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        IConnection connection = context.Connection;
        if (req.StructureType == 0 ||
            !Enum.IsDefined((StructureKind)req.StructureType) ||
            req.Rotation > (byte)StructureRotation.West)
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Invalid, MapOpCode.StructurePlace, ct).ConfigureAwait(false);
            return;
        }

        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        WorldMutationOutcome outcome = await _world.SubmitPlaceStructureAsync(
            connectionId,
            req.TileX,
            req.TileY,
            (StructureKind)req.StructureType,
            (StructureRotation)req.Rotation).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.StructurePlace, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x1107</c>. Places a batch of blueprints along a dragged line or rectangle (ADR-046).</summary>
    [PacketOpcode(MapOpCode.StructurePlaceBatch)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public async ValueTask HandleStructurePlaceBatchAsync(IPacketContext<MapStructurePlaceBatch> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        MapStructurePlaceBatch req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        IConnection connection = context.Connection;
        if (req.StructureType == 0 ||
            !Enum.IsDefined((StructureKind)req.StructureType) ||
            req.Rotation > (byte)StructureRotation.West ||
            req.TileXs is not { Length: > 0 and <= MapStructurePlaceBatch.MaxTiles } xs ||
            req.TileYs is not { Length: int yLen } ys ||
            yLen != xs.Length)
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Invalid, MapOpCode.StructurePlaceBatch, ct).ConfigureAwait(false);
            return;
        }

        (int X, int Y)[] coords = new (int X, int Y)[xs.Length];
        for (int i = 0; i < xs.Length; i++)
        {
            coords[i] = (xs[i], ys[i]);
        }

        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        WorldMutationOutcome outcome = await _world.SubmitPlaceStructureBatchAsync(
            connectionId,
            coords,
            (StructureKind)req.StructureType,
            (StructureRotation)req.Rotation).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.StructurePlaceBatch, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x1105</c>. Demolishes an existing constructed structure within range.</summary>
    [PacketOpcode(MapOpCode.StructureDemolish)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleStructureDemolishAsync(IPacketContext<MapStructureDemolish> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.StructureDemolish, (connId, req) =>
            _world.SubmitDemolishStructureAsync(connId, req.TileX, req.TileY));

    /// <summary>Opcode <c>0x1106</c>. Toggles a constructed door open or closed within range.</summary>
    [PacketOpcode(MapOpCode.DoorToggle)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleDoorToggleAsync(IPacketContext<MapDoorToggle> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.DoorToggle, (connId, req) =>
            _world.SubmitToggleDoorAsync(connId, req.TileX, req.TileY));

    /// <summary>Opcode <c>0x1108</c>. Starts or continues repair work on a damaged constructed structure within range.</summary>
    [PacketOpcode(MapOpCode.StructureRepair)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleStructureRepairAsync(IPacketContext<MapStructureRepair> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.StructureRepair, (connId, req) =>
            _world.SubmitRepairStructureAsync(connId, req.TileX, req.TileY));

    /// <summary>Opcode <c>0x1109</c>. Uninstalls a minifiable constructed structure within range and refunds its kit.</summary>
    [PacketOpcode(MapOpCode.StructureUninstall)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleStructureUninstallAsync(IPacketContext<MapStructureUninstall> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.StructureUninstall, (connId, req) =>
            _world.SubmitUninstallStructureAsync(connId, req.TileX, req.TileY));

    /// <summary>Opcode <c>0x110A</c>. Grants or revokes shared building and door access for a named character.</summary>
    [PacketOpcode(MapOpCode.BuildPermissionUpdate)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public async ValueTask HandleBuildPermissionUpdateAsync(IPacketContext<MapBuildPermissionUpdate> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        MapBuildPermissionUpdate req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        IConnection connection = context.Connection;
        string targetName = req.TargetCharacterName ?? string.Empty;
        if (string.IsNullOrWhiteSpace(targetName) || targetName.Length > 32)
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Invalid, MapOpCode.BuildPermissionUpdate, ct).ConfigureAwait(false);
            return;
        }

        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        WorldMutationOutcome outcome = await _world.SubmitBuildPermissionUpdateAsync(connectionId, targetName, req.Allow).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.BuildPermissionUpdate, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x110B</c>. Marks or clears an open-sky no-roof zone on a constructed tile within range.</summary>
    [PacketOpcode(MapOpCode.RoofToggle)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleRoofToggleAsync(IPacketContext<MapRoofToggle> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.RoofToggle, (connId, req) =>
            _world.SubmitToggleNoRoofAsync(connId, req.TileX, req.TileY, req.NoRoof));

    /// <summary>Opcode <c>0x110C</c>. Requests boarding a world portal or Skyhaven airship/balloon dock (ADR-050).</summary>
    [PacketOpcode(MapOpCode.PortalInteract)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandlePortalInteractAsync(IPacketContext<PortalInteract> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        PortalInteract req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);

        string targetWorldId = req.TargetWorldId ?? string.Empty;
        if (string.IsNullOrWhiteSpace(targetWorldId))
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Invalid, MapOpCode.PortalInteract, ct).ConfigureAwait(false);
            return;
        }

        WorldTransferOutcome outcome = await _world
            .SubmitPortalInteractAsync(connectionId, targetWorldId, req.PortalTileX, req.PortalTileY)
            .ConfigureAwait(false);

        if (outcome.Status != OpStatus.Ok)
        {
            await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.PortalInteract, ct).ConfigureAwait(false);
            return;
        }

        using PacketScope<WorldZoneTransfer> lease = PacketFactory<WorldZoneTransfer>.Acquire();
        WorldZoneTransfer transfer = lease.Value;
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
            using PacketScope<WorldEnvironmentSync> envLease = PacketFactory<WorldEnvironmentSync>.Acquire();
            WorldEnvironmentSync envPkt = envLease.Value;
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

    /// <summary>Opcode <c>0x110E</c>. Lists where the waystone used can take the player, or renames it (ADR-126).</summary>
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
            ? await _world.SubmitWaystoneCommandAsync(connectionId, kind, tileX, tileY, name).ConfigureAwait(false)
            : WaystoneListOutcome.Failed(OpStatus.Invalid);

        using PacketScope<WaystoneList> lease = PacketFactory<WaystoneList>.Acquire();
        Fill(lease.Value, outcome, tileX, tileY);
        await sender.ReplyAsync(lease.Value, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x110F</c>. Starts a prayer at a shrine within reach (ADR-126).</summary>
    [PacketOpcode(MapOpCode.ShrinePray)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public ValueTask HandleShrinePrayAsync(IPacketContext<ShrinePray> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.ShrinePray, (connId, req) =>
            _world.SubmitShrinePrayAsync(connId, req.TileX, req.TileY));

    // A pooled packet keeps nothing from its last use: every field is set.
    private static void Fill(WaystoneList packet, in WaystoneListOutcome outcome, int tileX, int tileY)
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
