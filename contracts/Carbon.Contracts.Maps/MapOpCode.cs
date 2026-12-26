// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps;

/// <summary>
/// Carbon map / world-terrain protocol opcodes.
/// <para>Range <c>0x1100–0x11FF</c> (inside the World State band) is reserved for the Map module.</para>
/// </summary>
/// <remarks>
/// Opcode layout within the Map range:
/// <list type="table">
///   <item><term>0x1101–0x110F</term><description>C2S — client to server</description></item>
///   <item><term>0x1110–0x111F</term><description>S2C — server response (request-response)</description></item>
///   <item><term>0x1120–0x112F</term><description>S2C — server stream (multi-packet)</description></item>
///   <item><term>0x1130–0x11FF</term><description>S2C — server push (async events, AoI broadcast)</description></item>
/// </list>
/// Write requests (harvest, place, demolish, door) are answered with
/// <see cref="Common.MutationResult"/>; the resulting world change reaches every client in range as a push.
/// </remarks>
public static class MapOpCode
{
    // ── C2S: Client → Server (0x1101–0x110F) ────────────────────────────────

    // 0x1101 was WorldInfoRequest, retired by ADR-038 (CharacterEnterWorld carries the world parameters): never reuse it.

    /// <summary>Client asks for the edits of one chunk (stream response of <see cref="ChunkDelta"/>).</summary>
    public const ushort ChunkRequest = 0x1102;

    /// <summary>Client damages the natural prop on a tile (chop / mine).</summary>
    public const ushort PropHarvest = 0x1103;

    /// <summary>Client places a structure on a tile.</summary>
    public const ushort StructurePlace = 0x1104;

    /// <summary>Client demolishes the structure on a tile.</summary>
    public const ushort StructureDemolish = 0x1105;

    /// <summary>Client opens or closes the door on a tile.</summary>
    public const ushort DoorToggle = 0x1106;

    /// <summary>Client places a batch of blueprints along a line or rectangle (max 32 tiles).</summary>
    public const ushort StructurePlaceBatch = 0x1107;

    /// <summary>Client requests repairing a damaged owned structure.</summary>
    public const ushort StructureRepair = 0x1108;

    /// <summary>Client requests uninstalling a minifiable structure back into its kit item.</summary>
    public const ushort StructureUninstall = 0x1109;

    /// <summary>Client grants or revokes shared building and door access for another character by name.</summary>
    public const ushort BuildPermissionUpdate = 0x110A;

    /// <summary>Client marks or clears a tile as a no-roof zone.</summary>
    public const ushort RoofToggle = 0x110B;

    /// <summary>Client requests boarding a world portal or Skyhaven airship/balloon dock (ADR-050).</summary>
    public const ushort PortalInteract = 0x110C;

    /// <summary>Plant, water, harvest or clear a farm plot (ADR-103).</summary>
    public const ushort FarmAction = 0x110D;

    /// <summary>List the destinations of a waystone or rename it (ADR-126).</summary>
    public const ushort WaystoneCommand = 0x110E;

    /// <summary>Pray at a shrine prop (ADR-126).</summary>
    public const ushort ShrinePray = 0x110F;

    // ── S2C: Server → Client request-response (0x1110–0x111F) ───────────────

    // 0x1110 was WorldInfo, the answer to WorldInfoRequest, retired by ADR-038: never reuse it.

    /// <summary>Destinations of the waystone used, the answer to <see cref="WaystoneCommand"/> (ADR-126).</summary>
    public const ushort WaystoneList = 0x1111;

    // ── S2C: Server → Client stream (0x1120–0x112F) ─────────────────────────

    /// <summary>One chunk's edits in a stream response to <see cref="ChunkRequest"/>.</summary>
    public const ushort ChunkDelta = 0x1120;

    // ── S2C: Server → Client push (0x1130–0x11FF) ───────────────────────────

    // 0x1130 was TileChanged, never sent, retired by ADR-038: never reuse it.

    /// <summary>A natural prop was damaged or destroyed (AoI broadcast).</summary>
    public const ushort PropChanged = 0x1131;

    /// <summary>A structure was placed, damaged, toggled or removed (AoI broadcast).</summary>
    public const ushort StructureChanged = 0x1132;

    /// <summary>A construction site (blueprint / frame) or a deconstruction changed stage or progress (AoI broadcast).</summary>
    public const ushort ConstructionChanged = 0x1133;

    /// <summary>Server transfers the active player into a different world zone without disconnecting (ADR-050).</summary>
    public const ushort WorldZoneTransfer = 0x1134;

    /// <summary>Server replicates authoritative time-of-day offset, freeze state, and weather to connected clients (ADR-065).</summary>
    public const ushort WorldEnvironmentSync = 0x1135;

    /// <summary>Server warns that lightning is about to strike a spot (AoI push, ADR-091).</summary>
    public const ushort LightningWarning = 0x1136;

    /// <summary>Server replicates the scheduled world boss and the receiver's contribution to it (ADR-102).</summary>
    public const ushort WorldBossStatus = 0x1137;

    /// <summary>State of farm plots (ADR-103).</summary>
    public const ushort FarmPlotSync = 0x1138;

    /// <summary>Server pushes the running seasonal event (ADR-109).</summary>
    public const ushort SeasonStatus = 0x1139;

    /// <summary>A player's prayer state and the shrines they used today (ADR-126).</summary>
    public const ushort ShrineStatus = 0x113A;

    /// <summary>A journey by waystone, recall scroll or balloon was begun, broken or refused (ADR-187 D6).</summary>
    public const ushort JourneyStatus = 0x113B;
}
