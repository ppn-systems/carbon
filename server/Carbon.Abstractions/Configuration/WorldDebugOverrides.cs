// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Abstractions.Configuration;

/// <summary>
/// Developer-only world overrides used by the screenshot review tool (<c>tools/screenshots</c>). They are read
/// from the host's own environment and only in Debug builds of the host (see
/// <c>DebugVariables</c>); nothing here is ever taken from a client.
/// </summary>
public sealed record WorldDebugOverrides
{
    /// <summary>Gets an explicit world tile every character enters the world at, if any.</summary>
    public (int X, int Y)? SpawnTile { get; init; }

    /// <summary>
    /// Gets the name of a biome (e.g. <c>DuneDesert</c>) whose nearest representative tile becomes the spawn
    /// tile, if any. <see cref="SpawnTile"/> wins when both are set.
    /// </summary>
    public string? SpawnBiome { get; init; }

    /// <summary>
    /// Gets the name of a point of interest type (e.g. <c>DesertVillage</c>): characters enter the world just south of
    /// the well of the nearest one (in front of a village's market stall). A village type may name a building role after a
    /// colon (e.g. <c>RiverVillage:Smithy</c>) to stand in front of that building instead. <see cref="SpawnTile"/> and
    /// <see cref="SpawnBiome"/> win when set.
    /// </summary>
    public string? SpawnPoi { get; init; }

    /// <summary>
    /// Gets the id of the world every character enters (e.g. <c>overworld</c>), if any. When unset, a biome, point of
    /// interest or offset override implies <c>overworld</c> (the hand-crafted starter hub has none of them); see
    /// <see cref="EntryWorldId"/>.
    /// </summary>
    public string? SpawnWorld { get; init; }

    /// <summary>
    /// Gets the world the spawn overrides apply to and every character enters, or <see langword="null"/> for the starter
    /// default world.
    /// </summary>
    public string? EntryWorldId => this.SpawnWorld ??
        (this.SpawnBiome is not null || this.SpawnPoi is not null || this.SpawnOffset != default ? "overworld" : null);

    /// <summary>Gets the offset, in tiles, applied to the resolved spawn tile.</summary>
    public (int X, int Y) SpawnOffset { get; init; }

    /// <summary>Gets the in-game hour (0..24) the world clock starts at, if any; it wins over a kept clock (ADR-200).</summary>
    public float? StartHour { get; init; }

    /// <summary>Gets the minimum level characters enter the world at (screenshots of mid-level UI), if any.</summary>
    public ushort? StartLevel { get; init; }

    /// <summary>
    /// Gets a value indicating whether new characters start with a forge review kit (a +8 iron sword, enhancement
    /// materials, protection scrolls and gold), for screenshot review of the forge window (ADR-024).
    /// </summary>
    public bool UseForgeKit { get; init; }

    /// <summary>Gets a value indicating whether new characters start with pets, for screenshot review (ADR-104).</summary>
    public bool UsePetKit { get; init; }

    /// <summary>Gets extra items granted to newly created characters (screenshots of enhanced gear, ADR-020).</summary>
    public IReadOnlyList<DebugStarterItem> StarterItems { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether new characters start with their gear worn to 40 % durability, for screenshot
    /// review of the blacksmith's repair mode (ADR-025).
    /// </summary>
    public bool UseWornGear { get; init; }

    /// <summary>
    /// Gets the durability shares (percent of max) the Debug kits' durable items start at, in slot order with the last
    /// repeating, for screenshot review of the durability warning colours (ADR-035); empty for none.
    /// </summary>
    public IReadOnlyList<int> WornGearPercents { get; init; } = [];

    /// <summary>
    /// Gets status effects every character enters the world with (ADR-029), in the persisted format: <c>v1</c> then
    /// <c>key:remainingMs:stacks:level</c> entries (ADR-036 D5), or level-1 <c>key:remainingMs:stacks</c> entries, joined
    /// by <c>;</c>, for screenshot review of the status strip; empty for none.
    /// </summary>
    public string StatusEffects { get; init; } = string.Empty;

    /// <summary>
    /// Gets a value indicating whether the trees nearest the spawn start at each growth stage in turn (stump, sapling,
    /// young, mature; ADR-040) and stay there, for screenshot review of the stage art.
    /// </summary>
    public bool UseTreeStages { get; init; }

    /// <summary>
    /// Gets a value indicating whether a grove of planted saplings and young trees starts south of the spawn (ADR-040),
    /// for screenshot review of planting.
    /// </summary>
    public bool UsePlantedGrove { get; init; }

    /// <summary>
    /// Gets a value indicating whether a burning furnace loaded with copper ore and coal starts beside the spawn (ADR-053),
    /// for screenshot review of the furnace and its window.
    /// </summary>
    public bool UseFurnace { get; init; }

    /// <summary>
    /// Gets the beds placed within reach of the spawn (ADR-206), a letter each for the side the head lies on; empty for
    /// none.
    /// </summary>
    public string Beds { get; init; } = string.Empty;

    /// <summary>
    /// Gets how many stages of the motherlode nearest the spawn start broken (<c>CARBON_DEBUG_LODE_STAGE=1..4</c>,
    /// ADR-194), for screenshot review of its stages.
    /// </summary>
    public byte LodeStage { get; init; }

    /// <summary>Gets the event forced on (<c>CARBON_DEBUG_SEASON=tet|…</c>, ADR-109), or empty to follow the calendar.</summary>
    public string Season { get; init; } = string.Empty;

    /// <summary>
    /// Gets a value indicating whether a field of farm plots, one column per crop and one row per stage, starts north of the
    /// spawn (ADR-103), for screenshot review of the crop drawings.
    /// </summary>
    public bool UseFarmField { get; init; }

    /// <summary>
    /// Gets a value indicating whether two villagers stand apart from the rest west of the spawn
    /// (<c>CARBON_DEBUG_MEETING</c>), for screenshot review of their exchanged look.
    /// </summary>
    public bool UseMeeting { get; init; }

    /// <summary>
    /// Gets the forge level (<c>0..10</c>) every new character's worn iron armour starts at (<c>CARBON_DEBUG_ARMOR_FX=level:lines</c>),
    /// for screenshots of the armour forge sheen and enchant aura on other players (ADR-055).
    /// </summary>
    public byte ArmorFxLevel { get; init; }

    /// <summary>Gets how many defense enchant lines (<c>0..4</c>) each worn armour piece starts with (see <see cref="ArmorFxLevel"/>).</summary>
    public byte ArmorFxLines { get; init; }

    /// <summary>
    /// Gets how many rooms of every rift run clear themselves shortly after they open
    /// (<c>CARBON_DEBUG_RIFT_CLEAR=0..4</c>), so a screenshot can reach the boss or the result.
    /// </summary>
    public byte RiftClearRooms { get; init; }

    /// <summary>Gets a value indicating whether any override is set.</summary>
    public bool IsActive => this.SpawnTile.HasValue || this.SpawnBiome is not null || this.SpawnPoi is not null || this.SpawnWorld is not null || this.StartHour.HasValue ||
        this.SpawnOffset != default || this.StartLevel.HasValue || this.UseForgeKit || this.UsePetKit || this.StarterItems.Count > 0 || this.UseWornGear || this.WornGearPercents.Count > 0 || this.ArmorFxLevel > 0 || this.ArmorFxLines > 0 ||
        this.StatusEffects.Length > 0 || this.UseTreeStages || this.UsePlantedGrove || this.UseFurnace || this.UseFarmField || this.UseMeeting || this.Season.Length > 0 || this.Beds.Length > 0 || this.RiftClearRooms > 0 || this.LodeStage > 0;
}
