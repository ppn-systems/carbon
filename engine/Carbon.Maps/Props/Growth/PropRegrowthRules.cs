// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Maps.Data;
using Carbon.Primitives.Time;
using Carbon.Primitives.Validation;

namespace Carbon.Maps.Props.Growth;

/// <summary>
/// How long a harvested natural prop takes to come back, from <c>resources/config/props.json</c> (ADR-040). The server
/// runs it (ADR-014). A prop type with no entry never comes back: stone, boulders, ore and fallen branches are gone for
/// good, and the infinite world replaces them with exploration. A plant that is listed comes back whole, and only where no
/// player sees it; a tree grows back through its stages (<see cref="Trees"/>).
/// </summary>
public sealed class PropRegrowthRules
{
    /// <summary>The config document name.</summary>
    public const string DocumentName = "props";

    /// <summary>Manifest resource name of the embedded <c>props.json</c>.</summary>
    public const string EmbeddedResourceName = "Carbon.Maps.Props.props.json";

    /// <summary>The longest delay a document may set (7 days).</summary>
    public const float MaxDelaySeconds = 7f * 24f * 3600f;

    /// <summary>The farthest <c>unseenWithinTiles</c> a document may set.</summary>
    public const int MaxUnseenWithinTiles = 128;

    private readonly FrozenDictionary<MapPropKind, float> _regrowSeconds;

    private PropRegrowthRules(float blockedRetrySeconds, int unseenWithinTiles, FrozenDictionary<MapPropKind, float> regrowSeconds, TreeGrowthRules trees)
    {
        this.Trees = trees;
        this.UnseenWithinTiles = unseenWithinTiles;
        this.BlockedRetrySeconds = blockedRetrySeconds;
        _regrowSeconds = regrowSeconds;
    }

    /// <summary>Gets how felled trees grow back through their stages (ADR-040 D1).</summary>
    public TreeGrowthRules Trees { get; }

    /// <summary>
    /// Gets the distance in tiles within which a living player is taken to see a tile: a plant that comes back whole
    /// waits until nobody is that near, so it never appears before anyone's eyes.
    /// </summary>
    public int UnseenWithinTiles { get; }

    /// <summary>
    /// Gets the seconds a prop that is due waits before it tries again when its tile is blocked (a structure, a
    /// construction site or a player stands there): it never comes back inside them.
    /// </summary>
    public float BlockedRetrySeconds { get; }

    /// <summary>
    /// Gets how near, in tiles, a living player keeps a due prop from changing: a tree between two stages waits only for
    /// one close by (<c>trees.deferWithinTiles</c>), so who planted it sees it grow up; a plant that comes back whole
    /// waits for anyone who could see it (<see cref="UnseenWithinTiles"/>).
    /// </summary>
    /// <param name="stage">The due prop's growth stage; <see cref="TreeGrowthStage.Mature"/> for a plant.</param>
    /// <returns>Tiles; 0 when nobody holds it back.</returns>
    public int WatchedWithinTiles(TreeGrowthStage stage) =>
        stage == TreeGrowthStage.Mature ? this.UnseenWithinTiles : this.Trees.DeferWithinTiles;

    /// <summary>Gets <see cref="BlockedRetrySeconds"/> in world ticks (at least 1).</summary>
    /// <param name="tickRate">World ticks per second.</param>
    /// <returns>Ticks.</returns>
    public ulong BlockedRetryTicks(int tickRate) => Math.Max(1UL, (ulong)SimulationTicks.Nearest(this.BlockedRetrySeconds, Math.Max(1, tickRate)));

    /// <summary>Gets the regrowth delay in seconds per prop type; a type that is not listed never comes back.</summary>
    internal IReadOnlyDictionary<MapPropKind, float> RegrowSeconds => _regrowSeconds;

    /// <summary>
    /// Gets the seconds until a prop of <paramref name="type"/> destroyed on a tile comes back, or 0 (never).
    /// </summary>
    /// <param name="type">The destroyed prop's type.</param>
    /// <returns>Seconds until it comes back; 0 when it never does.</returns>
    public float DelaySeconds(MapPropKind type) =>
        _regrowSeconds.TryGetValue(type, out float seconds) ? seconds : 0f;

    /// <summary>Converts <see cref="DelaySeconds"/> into world ticks (at least 1 when the prop comes back; 0 = never).</summary>
    /// <param name="type">The destroyed prop's type.</param>
    /// <param name="tickRate">World ticks per second.</param>
    /// <returns>Ticks until it comes back; 0 when it never does.</returns>
    public ulong DelayTicks(MapPropKind type, int tickRate)
    {
        float seconds = this.DelaySeconds(type);
        return seconds > 0f ? Math.Max(1UL, (ulong)SimulationTicks.Nearest(seconds, Math.Max(1, tickRate))) : 0UL;
    }

    /// <summary>Loads the copy of <c>props.json</c> embedded at build time (the server's default).</summary>
    /// <returns>The shipped rules.</returns>
    public static PropRegrowthRules LoadEmbedded()
    {
        using Stream stream = typeof(PropRegrowthRules).Assembly.GetManifestResourceStream(EmbeddedResourceName)
            ?? throw new InvalidOperationException("Embedded default config 'props.json' is missing.");
        using StreamReader reader = new(stream);
        return LoadFromJson(reader.ReadToEnd());
    }

    /// <summary>Parses and validates <c>props.json</c>.</summary>
    /// <param name="json">The document.</param>
    /// <returns>The rules.</returns>
    /// <exception cref="InvalidDataException">The document is malformed, names an unknown or mineral prop, or a value is out of range.</exception>
    public static PropRegrowthRules LoadFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            float retry = Number(root, "blockedRetrySeconds");
            Range(retry, 1f, 3600f, "blockedRetrySeconds");
            int unseen = PropHarvestTable.Integer(root, "unseenWithinTiles", 1, MaxUnseenWithinTiles, "unseenWithinTiles");

            Dictionary<MapPropKind, float> regrow = [];
            if (Required(root, "regrowSeconds", out JsonElement table))
            {
                foreach (JsonProperty entry in table.EnumerateObject())
                {
                    MapPropKind type = PropHarvestTable.ParseType(entry.Name);
                    if (MapProp.IsTree(type))
                    {
                        throw new InvalidDataException(
                            $"props.json 'regrowSeconds.{entry.Name}': trees grow back through the 'trees' stages (ADR-040 D1).");
                    }

                    if (MapProp.CategoryOf(type) != PropCategory.Flora)
                    {
                        throw new InvalidDataException(
                            $"props.json 'regrowSeconds.{entry.Name}': only flora regrows; stone and ore never come back (ADR-040 D2).");
                    }

                    float seconds = entry.Value.GetSingle();
                    Range(seconds, 1f, MaxDelaySeconds, "regrowSeconds." + entry.Name);
                    if (!regrow.TryAdd(type, seconds))
                    {
                        throw new InvalidDataException($"props.json 'regrowSeconds' lists '{entry.Name}' twice.");
                    }
                }
            }

            _ = Required(root, "trees", out JsonElement trees);
            return new PropRegrowthRules(retry, unseen, regrow.ToFrozenDictionary(), ParseTrees(trees));
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            throw new InvalidDataException($"props.json is invalid: {ex.Message}", ex);
        }
    }

    private static TreeGrowthRules ParseTrees(JsonElement trees)
    {
        _ = Required(trees, "stump", out JsonElement stump);
        _ = Required(trees, "sapling", out JsonElement sapling);
        _ = Required(trees, "young", out JsonElement young);
        _ = Required(trees, "mature", out JsonElement mature);
        _ = Required(trees, "dig", out JsonElement dig);
        TreeStageRule stumpRule = Stage(stump, "trees.stump", "durability", 1f, 10_000f);
        TreeStageRule saplingRule = Stage(sapling, "trees.sapling", "durability", 1f, 10_000f);
        TreeStageRule youngRule = Stage(young, "trees.young", "durabilityShare", 0.05f, 1f);
        int matureYield = PropHarvestTable.Integer(mature, "yield", 0, 99, "trees.mature.yield");
        float matureChance = Number(mature, "saplingChance");
        Range(matureChance, 0f, 1f, "trees.mature.saplingChance");
        float chance = Number(stump, "saplingChance");
        Range(chance, 0f, 1f, "trees.stump.saplingChance");
        int defer = PropHarvestTable.Integer(trees, "deferWithinTiles", 0, 64, "trees.deferWithinTiles");
        float bareHand = Number(dig, "bareHandDamage");
        Range(bareHand, 0.1f, 10_000f, "trees.dig.bareHandDamage");
        float axe = Number(dig, "axeEfficiency");
        Range(axe, 0f, 1f, "trees.dig.axeEfficiency");
        return new TreeGrowthRules(
            stumpRule, saplingRule, youngRule, matureYield, new SaplingChances(matureChance, chance), defer, new StumpDigging(bareHand, axe));
    }

    private static TreeStageRule Stage(JsonElement stage, string name, string durabilityKey, float minDurability, float maxDurability)
    {
        float seconds = Number(stage, "seconds");
        Range(seconds, 1f, MaxDelaySeconds, name + ".seconds");
        float durability = Number(stage, durabilityKey);
        Range(durability, minDurability, maxDurability, name + "." + durabilityKey);
        return new TreeStageRule(seconds, durability, PropHarvestTable.Integer(stage, "yield", 0, 99, name + ".yield"));
    }

    private static bool Required(JsonElement parent, string name, out JsonElement value) =>
        parent.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Object
            ? true
            : throw new InvalidDataException($"props.json is missing object '{name}'.");

    private static float Number(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out JsonElement value)
            ? value.GetSingle()
            : throw new InvalidDataException($"props.json is missing '{name}'.");

    private static void Range(float value, float min, float max, string name) =>
        ConfigRange.Require(value, min, max, "props.json", name);
}
