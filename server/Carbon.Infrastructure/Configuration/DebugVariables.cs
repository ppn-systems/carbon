// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Configuration;
#if DEBUG
using System.Globalization;
using System.Linq;
using Carbon.Contracts.Common.Seasons;
using Carbon.Economy.Seasons;
using Carbon.Items.Rift;
#endif

namespace Carbon.Infrastructure.Configuration;

/// <summary>
/// The developer's <c>CARBON_DEBUG_*</c> variables, for the screenshot tool. Read by Debug builds only; a wrong one
/// refuses the start, so that a capture never shows the wrong thing.
/// </summary>
internal static class DebugVariables
{
    /// <summary>The overrides; always empty in Release builds.</summary>
    public static WorldDebugOverrides Read(VariableReader variables)
    {
        ArgumentNullException.ThrowIfNull(variables);
#if DEBUG
        (byte armorLevel, byte armorLines) = DebugGearWords.ArmorFx(variables, "CARBON_DEBUG_ARMOR_FX");
        (bool wornGear, int[] wornPercents) = DebugGearWords.WornGear(variables, "CARBON_DEBUG_WORN_GEAR");
        ushort? level = (ushort?)variables.Number("CARBON_DEBUG_START_LEVEL", 1UL, ushort.MaxValue);
        return new WorldDebugOverrides
        {
            SpawnTile = Pair(variables, "CARBON_DEBUG_SPAWN_TILE"),
            SpawnBiome = variables.Text("CARBON_DEBUG_SPAWN_BIOME"),
            SpawnPoi = variables.Text("CARBON_DEBUG_SPAWN_POI"),
            SpawnWorld = variables.Text("CARBON_DEBUG_SPAWN_WORLD"),
            SpawnOffset = Pair(variables, "CARBON_DEBUG_SPAWN_OFFSET") ?? default,
            StartHour = Hour(variables, "CARBON_DEBUG_START_HOUR"),
            StartLevel = level > 1 ? level : null,
            UseForgeKit = variables.Switch("CARBON_DEBUG_FORGE_KIT") ?? false,
            UsePetKit = variables.Switch("CARBON_DEBUG_PETS") ?? false,
            StarterItems = DebugGearWords.StarterItems(variables, "CARBON_DEBUG_STARTER_ITEMS"),
            UseWornGear = wornGear,
            WornGearPercents = wornPercents,
            ArmorFxLevel = armorLevel,
            ArmorFxLines = armorLines,
            StatusEffects = variables.Text("CARBON_DEBUG_STATUS_EFFECTS") ?? string.Empty,
            UseTreeStages = variables.Switch("CARBON_DEBUG_TREE_STAGES") ?? false,
            UsePlantedGrove = variables.Switch("CARBON_DEBUG_PLANTED_GROVE") ?? false,
            UseFarmField = variables.Switch("CARBON_DEBUG_FARM") ?? false,
            UseMeeting = variables.Switch("CARBON_DEBUG_MEETING") ?? false,
            UseFurnace = variables.Switch("CARBON_DEBUG_FURNACE") ?? false,
            Beds = Facings(variables, "CARBON_DEBUG_BEDS"),
            Season = Season(variables, "CARBON_DEBUG_SEASON"),
            LodeStage = (byte)(variables.Number("CARBON_DEBUG_LODE_STAGE", 1UL, 4UL) ?? 0UL),
            RiftClearRooms = (byte)(variables.Number("CARBON_DEBUG_RIFT_CLEAR", 0UL, RiftRules.Rooms) ?? 0UL),
        };
#else
        return new WorldDebugOverrides();
#endif
    }

#if DEBUG
    private static (int X, int Y)? Pair(VariableReader variables, string name) =>
        variables.Text(name) is not { } raw
            ? null
            : raw.Split(',') is [string a, string b] &&
              int.TryParse(a, NumberStyles.Integer, CultureInfo.InvariantCulture, out int x) &&
              int.TryParse(b, NumberStyles.Integer, CultureInfo.InvariantCulture, out int y)
                ? (x, y)
                : throw VariableReader.Refusal(name, "two whole numbers 'x,y'", raw);

    private static float? Hour(VariableReader variables, string name) =>
        variables.Text(name) is not { } raw
            ? null
            : float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float hour) && hour >= 0f && hour < 24f
                ? hour
                : throw VariableReader.Refusal(name, "an hour from 0 to below 24", raw);

    // Up to two beds, each a letter for the side its head lies on.
    private static string Facings(VariableReader variables, string name) =>
        variables.Text(name) is not { } raw
            ? string.Empty
            : raw.Length is 1 or 2 && raw.All("nesw".Contains)
                ? raw
                : throw VariableReader.Refusal(name, "one or two of the letters n, e, s and w", raw);

    private static string Season(VariableReader variables, string name) =>
        variables.Text(name) is not { } raw
            ? string.Empty
            : SeasonCodes.TryParse(raw, out _)
                ? raw
                : throw VariableReader.Refusal(name, $"one of {string.Join(", ", Enum.GetValues<SeasonKind>().Select(SeasonCodes.Of))}", raw);
#endif
}
