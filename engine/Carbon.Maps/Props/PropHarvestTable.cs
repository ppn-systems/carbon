// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text.Json;
using Carbon.Maps.Data;
using Carbon.Maps.Props.Growth;

namespace Carbon.Maps.Props;

/// <summary>
/// What each harvestable prop type drops, from the <c>harvest</c> table of <c>resources/config/props.json</c>. Every prop
/// type that can be broken must have an entry, so a new prop cannot ship without a drop, and a wrong drop is a config
/// line, not a code branch. The server checks the item codes against <c>items.json</c> when it loads the config.
/// </summary>
public sealed class PropHarvestTable
{
    private readonly PropHarvestRule?[] _rules;

    private PropHarvestTable(PropHarvestRule?[] rules) => _rules = rules;

    /// <summary>Gets the rule for <paramref name="type"/>.</summary>
    /// <param name="type">The prop type.</param>
    /// <param name="rule">The rule, when the prop yields something.</param>
    /// <returns>Whether the prop type has a harvest entry (scenery such as shrines has none).</returns>
    public bool TryGet(MapPropKind type, out PropHarvestRule rule)
    {
        uint index = (uint)type;
        if (index < (uint)_rules.Length && _rules[index] is PropHarvestRule found)
        {
            rule = found;
            return true;
        }

        rule = default;
        return false;
    }

    /// <summary>Loads the <c>harvest</c> table from the copy of <c>props.json</c> embedded at build time.</summary>
    /// <returns>The shipped table.</returns>
    public static PropHarvestTable LoadEmbedded()
    {
        using Stream stream = typeof(PropHarvestTable).Assembly.GetManifestResourceStream(PropRegrowthRules.EmbeddedResourceName)
            ?? throw new InvalidOperationException("Embedded default config 'props.json' is missing.");
        using StreamReader reader = new(stream);
        return LoadFromJson(reader.ReadToEnd());
    }

    /// <summary>Parses and validates the <c>harvest</c> table of <c>props.json</c>.</summary>
    /// <param name="json">The whole <c>props.json</c> document.</param>
    /// <returns>The table.</returns>
    /// <exception cref="InvalidDataException">
    /// The table is missing or malformed, names an unknown or indestructible prop, gives a tree a quantity, or leaves a
    /// breakable prop type without an entry.
    /// </exception>
    public static PropHarvestTable LoadFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("harvest", out JsonElement harvest) || harvest.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("props.json is missing object 'harvest'.");
            }

            MapPropKind[] types = Enum.GetValues<MapPropKind>();
            PropHarvestRule?[] rules = new PropHarvestRule?[(int)types[^1] + 1];
            foreach (JsonProperty entry in harvest.EnumerateObject())
            {
                MapPropKind type = ParseType(entry.Name);
                if (!MapProp.BaselineDestructibility(type).IsDestructible)
                {
                    throw new InvalidDataException($"props.json 'harvest.{entry.Name}': the prop cannot be broken, so it drops nothing.");
                }

                if (rules[(int)type] is not null)
                {
                    throw new InvalidDataException($"props.json 'harvest' lists '{entry.Name}' twice.");
                }

                rules[(int)type] = ParseRule(entry.Value, "harvest." + entry.Name, MapProp.IsTree(type));
            }

            foreach (MapPropKind type in types)
            {
                // A motherlode pays each of its crew a share of the veins it is made of (ADR-194 D8), not a yield of its own.
                if (type != MapPropKind.Motherlode && MapProp.BaselineDestructibility(type).IsDestructible && rules[(int)type] is null)
                {
                    throw new InvalidDataException($"props.json 'harvest' has no entry for breakable prop '{type}'.");
                }
            }

            return new PropHarvestTable(rules);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            throw new InvalidDataException($"props.json is invalid: {ex.Message}", ex);
        }
    }

    private static PropHarvestRule ParseRule(JsonElement entry, string name, bool isTree)
    {
        string item = Code(entry, "item", name);
        int quantity = 0;
        if (isTree)
        {
            if (entry.TryGetProperty("quantity", out _))
            {
                throw new InvalidDataException($"props.json '{name}.quantity': a felled tree's yield comes from 'trees' (ADR-040 D1).");
            }
        }
        else
        {
            quantity = Integer(entry, "quantity", 1, 99, name + ".quantity");
        }

        uint xp = (uint)Integer(entry, "xp", 1, 10_000, name + ".xp");
        if (!entry.TryGetProperty("bonus", out JsonElement bonus))
        {
            return new PropHarvestRule(item, quantity, xp, null, 0f, 0);
        }

        string bonusName = name + ".bonus";
        float chance = bonus.TryGetProperty("chance", out JsonElement chanceElement)
            ? chanceElement.GetSingle()
            : throw new InvalidDataException($"props.json is missing '{bonusName}.chance'.");
        if (!float.IsFinite(chance) || chance <= 0f || chance > 1f)
        {
            throw new InvalidDataException($"props.json '{bonusName}.chance' = {chance} is outside (0, 1].");
        }

        return new PropHarvestRule(item, quantity, xp, Code(bonus, "item", bonusName), chance, Integer(bonus, "quantity", 1, 99, bonusName + ".quantity"));
    }

    private static string Code(JsonElement parent, string key, string name)
    {
        string? code = parent.TryGetProperty(key, out JsonElement element) ? element.GetString() : null;
        return string.IsNullOrWhiteSpace(code)
            ? throw new InvalidDataException($"props.json is missing '{name}.{key}'.")
            : code;
    }

    internal static int Integer(JsonElement parent, string key, int min, int max, string fullName)
    {
        int value = parent.TryGetProperty(key, out JsonElement element)
            ? element.GetInt32()
            : throw new InvalidDataException($"props.json is missing '{fullName}'.");
        return value >= min && value <= max
            ? value
            : throw new InvalidDataException($"props.json '{fullName}' = {value} is outside [{min}, {max}].");
    }

    internal static MapPropKind ParseType(string name)
    {
        // Enum.TryParse also accepts numbers ("17"); names only, so a renumbered enum cannot change what a key means.
        if (name.Length == 0 || !char.IsLetter(name[0]) ||
            !Enum.TryParse(name, ignoreCase: true, out MapPropKind type) || type == MapPropKind.None)
        {
            throw new InvalidDataException($"props.json names unknown prop type '{name}'.");
        }

        return type;
    }
}
