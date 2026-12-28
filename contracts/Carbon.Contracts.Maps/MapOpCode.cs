// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps;

/// <summary>
/// Opcodes of the map module, band <c>0x3000-0x3FFF</c> (ADR-191 D2): a request is even, the packet that answers only it is the
/// request + 1, and everything else the server sends starts at the band + <c>0x800</c>.
/// </summary>
public static class MapOpCode
{
    // ── Chunks ──────────────────────────────────────────────────────────────────
    // The chunks of the world a client keeps.

    /// <summary>Client asks for the edits of one chunk (stream response of <see cref="FetchMapChunkReply"/>).</summary>
    public const ushort FetchMapChunk = 0x3000;

    /// <summary>One chunk's edits in a stream response to <see cref="FetchMapChunk"/>.</summary>
    public const ushort FetchMapChunkReply = 0x3001;

    // ── Building ────────────────────────────────────────────────────────────────
    // Structures that players place, mend and take down, and who may.

    /// <summary>Client places a structure on a tile.</summary>
    public const ushort PlaceStructure = 0x3020;

    /// <summary>Client demolishes the structure on a tile.</summary>
    public const ushort DemolishStructure = 0x3022;

    /// <summary>Client places a batch of blueprints along a line or rectangle (max 32 tiles).</summary>
    public const ushort PlaceStructureBatch = 0x3024;

    /// <summary>Client requests repairing a damaged owned structure.</summary>
    public const ushort RepairStructure = 0x3026;

    /// <summary>Client requests uninstalling a minifiable structure back into its kit item.</summary>
    public const ushort UninstallStructure = 0x3028;

    /// <summary>Client grants or revokes shared building and door access for another character by name.</summary>
    public const ushort SetBuildAccess = 0x302A;

    /// <summary>Client marks or clears a tile as a no-roof zone.</summary>
    public const ushort SetNoRoofZone = 0x302C;

    /// <summary>A structure was placed, damaged, toggled or removed (AoI broadcast).</summary>
    public const ushort MapStructureChangedEvent = 0x3820;

    /// <summary>A construction site (blueprint / frame) or a deconstruction changed stage or progress (AoI broadcast).</summary>
    public const ushort MapConstructionChangedEvent = 0x3821;

    // ── Doors ───────────────────────────────────────────────────────────────────
    // Opening and closing doors.

    /// <summary>Client opens or closes the door on a tile.</summary>
    public const ushort ToggleDoor = 0x3040;

    // ── Harvesting ──────────────────────────────────────────────────────────────
    // Props of the world that are harvested.

    /// <summary>Client damages the natural prop on a tile (chop / mine).</summary>
    public const ushort HarvestProp = 0x3060;

    /// <summary>A natural prop was damaged or destroyed (AoI broadcast).</summary>
    public const ushort MapPropChangedEvent = 0x3860;

    // ── Farming ─────────────────────────────────────────────────────────────────
    // Plots, crops and what is done to them.

    // 0x3080 retired: it was FarmAction.

    /// <summary>Sow the held seed (ADR-103).</summary>
    public const ushort PlantCrop = 0x3082;

    /// <summary>Water a plot or fill the can (ADR-103).</summary>
    public const ushort WaterPlot = 0x3084;

    /// <summary>Harvest a ripe crop (ADR-103).</summary>
    public const ushort HarvestPlot = 0x3086;

    /// <summary>Pull up what stands on a plot (ADR-103).</summary>
    public const ushort ClearPlot = 0x3088;

    /// <summary>State of farm plots (ADR-103).</summary>
    public const ushort FarmPlotsChangedEvent = 0x3880;

    // ── Travel ──────────────────────────────────────────────────────────────────
    // Portals, waystones, changes of zone and journeys.

    /// <summary>Client requests boarding a world portal or Skyhaven airship/balloon dock (ADR-050).</summary>
    public const ushort UsePortal = 0x30A0;

    // 0x30A2 retired: it was WaystoneCommand.

    /// <summary>List the destinations of the waystone used (ADR-126).</summary>
    public const ushort ListWaystones = 0x30A4;

    /// <summary>Rename the waystone used (ADR-126).</summary>
    public const ushort RenameWaystone = 0x30A6;

    // 0x30A3 retired: it was ListWaystonesReply.

    /// <summary>Destinations of the waystone used, the answer to <see cref="ListWaystones"/> and <see cref="RenameWaystone"/> (ADR-126).</summary>
    public const ushort ListWaystonesReply = 0x38A2;

    /// <summary>Server transfers the active player into a different world zone without disconnecting (ADR-050).</summary>
    public const ushort WorldZoneTransferredEvent = 0x38A0;

    /// <summary>A journey by waystone, recall scroll or balloon was begun, broken or refused (ADR-187 D6).</summary>
    public const ushort JourneyChangedEvent = 0x38A1;

    // ── Shrines ─────────────────────────────────────────────────────────────────
    // Praying at shrines.

    /// <summary>Pray at a shrine prop (ADR-126).</summary>
    public const ushort PrayAtShrine = 0x30C0;

    /// <summary>A player's prayer state and the shrines they used today (ADR-126).</summary>
    public const ushort ShrineChangedEvent = 0x38C0;

    // ── Environment ─────────────────────────────────────────────────────────────
    // Weather, moon, season, lightning and night events.

    /// <summary>Server replicates authoritative time-of-day offset, freeze state, and weather to connected clients (ADR-065).</summary>
    public const ushort WorldEnvironmentChangedEvent = 0x38E0;

    /// <summary>Server warns that lightning is about to strike a spot (AoI push, ADR-091).</summary>
    public const ushort LightningWarningEvent = 0x38E1;

    /// <summary>Server pushes the running seasonal event (ADR-109).</summary>
    public const ushort SeasonChangedEvent = 0x38E2;

    // ── Days ────────────────────────────────────────────────────────────────────
    // The night a player sleeps through (ADR-200).

    /// <summary>Sleep until dawn, in a singleplayer world (ADR-200 D6).</summary>
    public const ushort SleepUntilDawn = 0x3100;

    /// <summary>Whether the night can be slept through, and how that sleep goes (ADR-200 D7).</summary>
    public const ushort NightSleepChangedEvent = 0x3900;
}
