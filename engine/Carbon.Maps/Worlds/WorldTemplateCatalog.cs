// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using Carbon.Contracts.Common.Worlds;
using Carbon.Maps.Travel;

namespace Carbon.Maps.Worlds;

/// <summary>
/// Loads and indexes <see cref="WorldTemplate"/> definitions from <c>worlds.json</c> (ADR-050).
/// </summary>
public sealed class WorldTemplateCatalog
{
    private const string EmbeddedResourceName = "Carbon.Maps.Worlds.worlds.json";

    private readonly Dictionary<string, WorldTemplate> _byId;
    private readonly List<WorldTemplate> _all;

    private WorldTemplateCatalog(List<WorldTemplate> all)
    {
        if (all.Count == 0)
        {
            throw new InvalidDataException("World template catalog must define at least one world.");
        }

        _all = all;
        _byId = new Dictionary<string, WorldTemplate>(all.Count, StringComparer.OrdinalIgnoreCase);
        WorldTemplate? starter = null;
        for (int i = 0; i < all.Count; i++)
        {
            WorldTemplate template = all[i];
            if (template.TileSize <= 0f || template.Frequency <= 0f)
            {
                throw new InvalidDataException($"World '{template.WorldId}' must specify positive TileSize and Frequency.");
            }

            if (!WorldGeneratorKinds.IsKnown(template.GeneratorKind))
            {
                throw new InvalidDataException($"World '{template.WorldId}' names the unknown generator '{template.GeneratorKind}'; the known ones are " +
                    $"{string.Join(", ", WorldGeneratorKinds.All)}.");
            }

            if (!_byId.TryAdd(template.WorldId, template))
            {
                throw new InvalidDataException($"Duplicate world template id '{template.WorldId}'.");
            }

            if (starter is null && template.IsStarterDefault)
            {
                starter = template;
            }
        }

        RequireOneTerrainToASeed(all);
        RequireUndergroundOnTheSurfaceSeed(all);
        this.StarterDefault = starter ?? all[0];
    }

    // The entrances of a terrain are kept by seed, frequency and tile size (CaveEntranceBook): worlds of one seed are
    // meant to lie over one another, so they share the other two.
    private static void RequireOneTerrainToASeed(List<WorldTemplate> all)
    {
        for (int i = 1; i < all.Count; i++)
        {
            WorldTemplate first = all.Find(world => world.OwnSeed == all[i].OwnSeed)!;
            if (all[i].Frequency != first.Frequency || all[i].TileSize != first.TileSize)
            {
                throw new InvalidDataException(
                    $"World '{all[i].WorldId}' has the seed of '{first.WorldId}', so it must have its frequency and tileSize.");
            }
        }
    }

    // A world under the ground grows its own copy of the surface from its seed: with another seed the ways between the two do not meet.
    private static void RequireUndergroundOnTheSurfaceSeed(List<WorldTemplate> all)
    {
        WorldTemplate? surface = all.Find(world => world.IsSurface);
        if (surface is null)
        {
            return;
        }

        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].IsUnderground && all[i].OwnSeed != surface.OwnSeed)
            {
                throw new InvalidDataException(
                    $"World '{all[i].WorldId}' must have the worldSeed of '{surface.WorldId}', or neither has one, and its frequency and tileSize: " +
                    "its entrances lie above.");
            }
        }
    }

    /// <summary>All configured world templates in catalog order.</summary>
    public IReadOnlyList<WorldTemplate> All => _all;

    /// <summary>Starter default world template (typically <c>"skyhaven"</c>).</summary>
    public WorldTemplate StarterDefault { get; }

    /// <summary>Looks up a world template by identifier.</summary>
    internal bool TryGet(string worldId, out WorldTemplate? template)
    {
        if (string.IsNullOrWhiteSpace(worldId))
        {
            template = null;
            return false;
        }

        return _byId.TryGetValue(worldId, out template);
    }

    /// <summary>Loads the embedded <c>worlds.json</c> shipped with <c>Carbon.Maps</c>.</summary>
    public static WorldTemplateCatalog LoadEmbedded()
    {
        Assembly asm = typeof(WorldTemplateCatalog).Assembly;
        using Stream stream = asm.GetManifestResourceStream(EmbeddedResourceName)
            ?? throw new InvalidOperationException($"Embedded world catalog '{EmbeddedResourceName}' was not found.");
        return ParseStream(stream);
    }

    /// <summary>Parses and validates <c>worlds.json</c> from JSON text (ADR-069).</summary>
    public static WorldTemplateCatalog LoadFromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            return ParseDocument(doc);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or ArgumentException or FormatException or InvalidOperationException)
        {
            throw new InvalidDataException($"worlds.json is malformed: {ex.Message}", ex);
        }
    }

    /// <summary>Loads <c>worlds.json</c> from raw UTF-8 JSON bytes without copying (ADR-069).</summary>
    public static WorldTemplateCatalog LoadFromJson(ReadOnlySpan<byte> utf8)
    {
        if (utf8.IsEmpty)
        {
            throw new InvalidDataException("worlds.json payload is empty.");
        }

        try
        {
            Utf8JsonReader reader = new(utf8);
            using JsonDocument doc = JsonDocument.ParseValue(ref reader);
            return ParseDocument(doc);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or ArgumentException or FormatException or InvalidOperationException)
        {
            throw new InvalidDataException($"worlds.json is malformed: {ex.Message}", ex);
        }
    }

    private static WorldTemplateCatalog ParseStream(Stream stream)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(stream);
            return ParseDocument(doc);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or ArgumentException or FormatException or InvalidOperationException)
        {
            throw new InvalidDataException($"worlds.json is malformed: {ex.Message}", ex);
        }
    }

    private static JourneyTimings ParseJourneys(JsonElement root) =>
        root.TryGetProperty("journeys", out JsonElement j)
            ? new JourneyTimings(
                j.GetProperty("waystoneSeconds").GetSingle(),
                j.GetProperty("recallSeconds").GetSingle(),
                j.GetProperty("balloonSeconds").GetSingle(),
                j.GetProperty("breakDistance").GetSingle()).Validated()
            : throw new InvalidDataException("worlds.json must name the times of the journeys.");

    private static WorldTemplateCatalog ParseDocument(JsonDocument doc)
    {
        JsonElement worldsArray = doc.RootElement.GetProperty("worlds");
        List<WorldTemplate> templates = new(worldsArray.GetArrayLength());
        JourneyTimings journeys = ParseJourneys(doc.RootElement);

        foreach (JsonElement w in worldsArray.EnumerateArray())
        {
            string worldId = w.GetProperty("worldId").GetString()
                ?? throw new InvalidDataException("World entry missing worldId.");
            string rawKind = w.GetProperty("worldKind").GetString() ?? "Overworld";
            WorldKind worldKind = Enum.Parse<WorldKind>(rawKind, ignoreCase: true);
            string generatorKind = w.GetProperty("generatorKind").GetString() ?? "procedural";
            ulong? ownSeed = w.TryGetProperty("worldSeed", out JsonElement seedEl) ? seedEl.GetUInt64() : null;
            float tileSize = w.GetProperty("tileSize").GetSingle();
            float frequency = w.GetProperty("frequency").GetSingle();
            bool isStarterDefault = w.TryGetProperty("isStarterDefault", out JsonElement starterEl) && starterEl.GetBoolean();

            List<WorldPortalLink> portals = [];
            if (w.TryGetProperty("portals", out JsonElement portalsEl))
            {
                foreach (JsonElement p in portalsEl.EnumerateArray())
                {
                    string portalId = p.GetProperty("portalId").GetString() ?? string.Empty;
                    int tileX = p.GetProperty("tileX").GetInt32();
                    int tileY = p.GetProperty("tileY").GetInt32();
                    bool isSpawnRelative = p.TryGetProperty("isSpawnRelative", out JsonElement relEl) && relEl.GetBoolean();
                    string targetWorldId = p.GetProperty("targetWorldId").GetString() ?? string.Empty;
                    string labelKey = p.TryGetProperty("labelKey", out JsonElement lblEl) ? (lblEl.GetString() ?? string.Empty) : string.Empty;
                    portals.Add(new WorldPortalLink(portalId, tileX, tileY, isSpawnRelative, targetWorldId, labelKey));
                }
            }

            templates.Add(new WorldTemplate(
                worldId,
                worldKind,
                generatorKind,
                ownSeed,
                tileSize,
                frequency,
                isStarterDefault,
                portals)
            {
                Journeys = journeys,
            });
        }

        return new WorldTemplateCatalog(templates);
    }
}
