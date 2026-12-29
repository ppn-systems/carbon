// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Rooms;

namespace Carbon.Maps.Building.Structures;

/// <summary>Reads the parts of <c>structures.json</c> and refuses what breaks its rules.</summary>
internal static class StructureCatalogReader
{
    private const int MaxLightRadiusTiles = 32;

    /// <summary>Reads the global construction rules; a rule left out keeps its default.</summary>
    /// <exception cref="FormatException">A rule is out of range.</exception>
    public static BuildingRules ReadRules(JsonElement root)
    {
        BuildingRules rules = new()
        {
            DeconstructRefundFraction = ReadFraction(root, "deconstructRefundFraction", BuildingRules.Default.DeconstructRefundFraction),
            DestroyedDropFraction = ReadFraction(root, "destroyedDropFraction", BuildingRules.Default.DestroyedDropFraction),
            DeconstructWorkFraction = ReadFraction(root, "deconstructWorkFraction", BuildingRules.Default.DeconstructWorkFraction),
            BuilderReachTiles = ReadInt(root, "builderReachTiles", BuildingRules.Default.BuilderReachTiles),
            PlacementReachTiles = ReadInt(root, "placementReachTiles", BuildingRules.Default.PlacementReachTiles),
            BuilderWorkPerSecond = ReadFloat(root, "builderWorkPerSecond", BuildingRules.Default.BuilderWorkPerSecond),
            Cosiness = CosinessRules.Read(root),
            Defence = Carbon.Maps.Building.Defence.DefenceRules.Read(root)
        };

        if (!(rules.BuilderWorkPerSecond > 0f))
        {
            throw new FormatException("'builderWorkPerSecond' must be positive.");
        }

        return rules;
    }

    /// <summary>Reads every entry of the <c>structures</c> array, in file order.</summary>
    /// <exception cref="FormatException">The array is missing or an entry breaks a rule.</exception>
    public static List<StructureDefinition> ReadDefinitions(JsonElement root)
    {
        if (!root.TryGetProperty("structures", out JsonElement structures) || structures.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException("structures.json must contain a 'structures' array.");
        }

        List<StructureDefinition> definitions = new(structures.GetArrayLength());
        foreach (JsonElement element in structures.EnumerateArray())
        {
            definitions.Add(ReadDefinition(element));
        }

        return definitions;
    }

    // The order of the reads decides which refusal an entry with several faults gets.
    private static StructureDefinition ReadDefinition(JsonElement element)
    {
        string id = ReadRequiredString(element, "id");
        StructureKind type = ReadType(element, id);
        ReadOnlyCollection<MaterialCost> cost = ReadCost(element, id);
        (int width, int height) = ReadFootprint(element, id);
        (float work, float hitPoints) = ReadWorkAndHitPoints(element, id);
        byte toolTier = ReadToolTier(element, id);
        (bool hasInteractionCell, int interactionDx, int interactionDy) = ReadInteractionOffset(element, id);
        int supportOverlayRadius = ReadSupportOverlayRadius(element, id);
        string? replaceGroup = ReadReplaceGroup(element);
        int doorOpenTicks = ReadDoorOpenTicks(element, id);
        StructureCategory category = ReadEnum<StructureCategory>(element, "category", id);
        StructurePassability passability = ReadPassability(element, category, id);
        float coverFraction = ReadFraction(element, "coverFraction", 0f);
        float trapDamage = ReadTrapDamage(element, id);
        int cosiness = ReadPoints(element, "cosiness", CosinessRules.MaxPiecePoints, id);
        int lightRadius = ReadPoints(element, "lightRadius", MaxLightRadiusTiles, id);

        return new StructureDefinition
        {
            LightRadiusTiles = lightRadius,
            Cosiness = cosiness,
            Id = id,
            Type = type,
            Category = category,
            Material = ReadEnum<StructureMaterial>(element, "material", id),
            Cost = cost,
            WorkAmount = work,
            HitPoints = hitPoints,
            ToolTier = toolTier,
            Affordance = ReadEnum<TerrainAffordance>(element, "affordance", id),
            Width = width,
            Height = height,
            Rotatable = ReadBool(element, "rotatable"),
            RequiresFloor = ReadBool(element, "requiresFloor"),
            RequiresWallsOnSides = ReadBool(element, "requiresWallsOnSides"),
            MoveSpeedMultiplier = ReadFloat(element, "moveSpeed", 0f),
            HasInteractionCell = hasInteractionCell,
            InteractionOffsetX = interactionDx,
            InteractionOffsetY = interactionDy,
            SupportOverlayRadius = supportOverlayRadius,
            ReplaceGroup = replaceGroup,
            CanPlaceOverWall = ReadBool(element, "canPlaceOverWall"),
            Minifiable = ReadBool(element, "minifiable"),
            DoorOpenTicks = doorOpenTicks,
            Passability = passability,
            CoverFraction = coverFraction,
            TrapDamage = trapDamage,
            IsBridge = ReadBool(element, "isBridge"),
            Buildable = ReadBoolOrDefault(element, "buildable", true),
        };
    }

    private static StructureKind ReadType(JsonElement element, string id)
    {
        StructureKind type = ReadEnum<StructureKind>(element, "type", id);
        return type != StructureKind.None ? type : throw new FormatException($"Structure '{id}' cannot use type None.");
    }

    private static ReadOnlyCollection<MaterialCost> ReadCost(JsonElement element, string id)
    {
        List<MaterialCost> cost = [];
        if (element.TryGetProperty("cost", out JsonElement costArray))
        {
            foreach (JsonElement entry in costArray.EnumerateArray())
            {
                string item = ReadRequiredString(entry, "item");
                int quantity = ReadInt(entry, "qty", 0);
                if (quantity <= 0)
                {
                    throw new FormatException($"Structure '{id}' has a non-positive quantity for '{item}'.");
                }

                cost.Add(new MaterialCost(item, quantity));
            }
        }

        return cost.AsReadOnly();
    }

    private static (int Width, int Height) ReadFootprint(JsonElement element, string id)
    {
        int width = 1;
        int height = 1;
        if (element.TryGetProperty("size", out JsonElement size))
        {
            if (size.ValueKind != JsonValueKind.Array || size.GetArrayLength() != 2)
            {
                throw new FormatException($"Structure '{id}' size must be [width, height].");
            }

            width = size[0].GetInt32();
            height = size[1].GetInt32();
        }

        if (width is < 1 or > ConstructionSite.MaxFootprintSide || height is < 1 or > ConstructionSite.MaxFootprintSide)
        {
            throw new FormatException($"Structure '{id}' footprint must be between 1 and {ConstructionSite.MaxFootprintSide} tiles per side.");
        }

        return (width, height);
    }

    private static (float Work, float HitPoints) ReadWorkAndHitPoints(JsonElement element, string id)
    {
        float work = ReadFloat(element, "work", 0f);
        float hitPoints = ReadFloat(element, "hitPoints", 0f);
        if (work <= 0f || hitPoints <= 0f)
        {
            throw new FormatException($"Structure '{id}' must have positive work and hitPoints.");
        }

        return (work, hitPoints);
    }

    private static byte ReadToolTier(JsonElement element, string id)
    {
        int toolTier = ReadInt(element, "toolTier", 0);
        return toolTier is >= 0 and <= byte.MaxValue
            ? (byte)toolTier
            : throw new FormatException($"Structure '{id}' toolTier is out of range.");
    }

    private static (bool HasCell, int Dx, int Dy) ReadInteractionOffset(JsonElement element, string id)
    {
        if (!element.TryGetProperty("interactionOffset", out JsonElement offset))
        {
            return (false, 0, 0);
        }

        if (offset.ValueKind != JsonValueKind.Array || offset.GetArrayLength() != 2)
        {
            throw new FormatException($"Structure '{id}' interactionOffset must be [dx, dy].");
        }

        return (true, offset[0].GetInt32(), offset[1].GetInt32());
    }

    private static int ReadSupportOverlayRadius(JsonElement element, string id)
    {
        int radius = ReadInt(element, "supportOverlayRadius", 0);
        return radius >= 0 ? radius : throw new FormatException($"Structure '{id}' supportOverlayRadius must be non-negative.");
    }

    private static string? ReadReplaceGroup(JsonElement element) =>
        element.TryGetProperty("replaceGroup", out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static int ReadDoorOpenTicks(JsonElement element, string id)
    {
        int ticks = ReadInt(element, "doorOpenTicks", 15);
        return ticks >= 1 ? ticks : throw new FormatException($"Structure '{id}' doorOpenTicks must be positive.");
    }

    private static StructurePassability ReadPassability(JsonElement element, StructureCategory category, string id)
    {
        if (element.TryGetProperty("passability", out JsonElement value) && value.ValueKind == JsonValueKind.String)
        {
            return ReadEnum<StructurePassability>(element, "passability", id);
        }

        return category == StructureCategory.Floor ? StructurePassability.Standable : StructurePassability.Impassable;
    }

    private static float ReadTrapDamage(JsonElement element, string id)
    {
        float damage = ReadFloat(element, "trapDamage", 0f);
        if (damage < 0f || float.IsNaN(damage))
        {
            throw new FormatException($"Structure '{id}' trapDamage must be non-negative.");
        }

        return damage;
    }

    private static int ReadPoints(JsonElement element, string name, int max, string id)
    {
        int points = ReadInt(element, name, 0);
        return points >= 0 && points <= max
            ? points
            : throw new FormatException($"Structure '{id}' {name} must be between 0 and {max}.");
    }

    private static TEnum ReadEnum<TEnum>(JsonElement element, string name, string id)
        where TEnum : struct, Enum
    {
        string raw = ReadRequiredString(element, name);
        if (!Enum.TryParse(raw, ignoreCase: false, out TEnum value) || !Enum.IsDefined(value) || char.IsDigit(raw[0]))
        {
            throw new FormatException($"Structure '{id}' has unknown {name} '{raw}'.");
        }

        return value;
    }

    private static string ReadRequiredString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw new FormatException($"Missing or empty string property '{name}'.");
        }

        return value.GetString()!;
    }

    private static int ReadInt(JsonElement element, string name, int fallback) =>
        element.TryGetProperty(name, out JsonElement value) ? value.GetInt32() : fallback;

    private static float ReadFloat(JsonElement element, string name, float fallback) =>
        element.TryGetProperty(name, out JsonElement value) ? value.GetSingle() : fallback;

    private static bool ReadBool(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.GetBoolean();

    private static bool ReadBoolOrDefault(JsonElement element, string name, bool fallback) =>
        element.TryGetProperty(name, out JsonElement value) ? value.GetBoolean() : fallback;

    private static float ReadFraction(JsonElement element, string name, float fallback)
    {
        float value = ReadFloat(element, name, fallback);
        if (value is < 0f or > 1f || float.IsNaN(value))
        {
            throw new FormatException(string.Create(CultureInfo.InvariantCulture, $"'{name}' must be between 0 and 1 (was {value})."));
        }

        return value;
    }
}
