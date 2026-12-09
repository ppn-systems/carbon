// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Carbon.Progression.Serialization;

namespace Carbon.Progression.Actors;

/// <summary>
/// Immutable, data-driven catalog of friendly NPC archetypes parsed from <c>npcs.json</c> (ADR-069).
/// </summary>
public sealed class NpcCatalog
{
    /// <summary>Config document base name without extension.</summary>
    public const string DocumentName = "npcs";

    private const string EmbeddedResourceName = "Carbon.Progression.Config.npcs.json";

    private readonly NpcArchetypeSpec[] _specs;
    private readonly FrozenDictionary<ushort, NpcArchetypeSpec> _byId;
    private readonly FrozenDictionary<string, NpcArchetypeSpec> _byCode;

    private NpcCatalog(
        NpcArchetypeSpec[] specs,
        FrozenDictionary<ushort, NpcArchetypeSpec> byId,
        FrozenDictionary<string, NpcArchetypeSpec> byCode)
    {
        _specs = specs;
        _byId = byId;
        _byCode = byCode;
    }

    /// <summary>Gets the immutable built-in catalog parsed from embedded <c>npcs.json</c>.</summary>
    public static NpcCatalog Embedded { get; } = LoadEmbedded();

    /// <summary>Gets total registered NPC archetypes.</summary>
    public int Count => _specs.Length;

    /// <summary>Gets all registered NPC specs.</summary>
    public ReadOnlySpan<NpcArchetypeSpec> All => _specs;

    /// <summary>Attempts to resolve specs for <paramref name="archetypeId"/>.</summary>
    public bool TryGetSpec(ushort archetypeId, out NpcArchetypeSpec spec) =>
        _byId.TryGetValue(archetypeId, out spec);

    /// <summary>Attempts to resolve specs by stable string <paramref name="code"/>.</summary>
    public bool TryGetByCode(string code, out NpcArchetypeSpec spec)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            spec = default;
            return false;
        }

        return _byCode.TryGetValue(code.Trim(), out spec);
    }

    /// <summary>Resolves specs for <paramref name="archetypeId"/> (falls back to the first declared NPC when unknown).</summary>
    public NpcArchetypeSpec GetSpec(ushort archetypeId) =>
        _byId.TryGetValue(archetypeId, out NpcArchetypeSpec spec) ? spec : _specs[0];

    /// <summary>Loads the embedded <c>npcs.json</c> baseline.</summary>
    public static NpcCatalog LoadEmbedded()
    {
        using Stream stream = typeof(NpcCatalog).Assembly.GetManifestResourceStream(EmbeddedResourceName)
            ?? throw new InvalidDataException($"Missing embedded resource '{EmbeddedResourceName}'.");
        using StreamReader reader = new(stream, Encoding.UTF8);
        return LoadFromJson(reader.ReadToEnd());
    }

    /// <summary>Parses and validates an <c>npcs.json</c> document.</summary>
    public static NpcCatalog LoadFromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        NpcCatalogDocument doc;
        try
        {
            doc = JsonSerializer.Deserialize(json, ProgressionJsonContext.Default.NpcCatalogDocument)
                ?? throw new InvalidDataException("npcs.json deserialized to null.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"npcs.json is malformed: {ex.Message}", ex);
        }

        if (doc.Npcs.Count == 0)
        {
            throw new InvalidDataException("npcs.json must declare at least one NPC.");
        }

        NpcArchetypeSpec[] specs = new NpcArchetypeSpec[doc.Npcs.Count];
        Dictionary<ushort, NpcArchetypeSpec> byId = new(doc.Npcs.Count);
        Dictionary<string, NpcArchetypeSpec> byCode = new(doc.Npcs.Count, StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < doc.Npcs.Count; i++)
        {
            NpcDefinitionDto dto = doc.Npcs[i];
            if (dto.ArchetypeId == 0 || string.IsNullOrWhiteSpace(dto.Name))
            {
                throw new InvalidDataException($"NPC entry #{i} must specify positive archetypeId and non-empty name.");
            }

            if (dto.Level is < 1 or > byte.MaxValue)
            {
                throw new InvalidDataException($"NPC '{dto.ArchetypeId}' level {dto.Level} must be in 1..255.");
            }

            if (!float.IsFinite(dto.Radius) || dto.Radius <= 0f)
            {
                throw new InvalidDataException($"NPC '{dto.ArchetypeId}' radius {dto.Radius} must be positive and finite.");
            }

            NpcCapabilities caps = ParseCapabilities(dto);
            NpcArchetypeSpec spec = new(
                dto.ArchetypeId,
                dto.Name.Trim(),
                (byte)dto.Level,
                dto.Radius,
                caps);

            if (!byId.TryAdd(dto.ArchetypeId, spec))
            {
                throw new InvalidDataException($"Duplicate NPC archetypeId '{dto.ArchetypeId}' in npcs.json.");
            }

            if (!string.IsNullOrWhiteSpace(dto.Code))
            {
                string code = dto.Code.Trim();
                if (!byCode.TryAdd(code, spec))
                {
                    throw new InvalidDataException($"Duplicate NPC code '{code}' in npcs.json.");
                }
            }

            specs[i] = spec;
        }

        return new NpcCatalog(
            specs,
            byId.ToFrozenDictionary(),
            byCode.Count == 0 ? FrozenDictionary<string, NpcArchetypeSpec>.Empty : byCode.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase));
    }

    private static NpcCapabilities ParseCapabilities(NpcDefinitionDto dto)
    {
        NpcCapabilities caps = NpcCapabilities.None;
        for (int c = 0; c < dto.Capabilities.Count; c++)
        {
            string rawCap = dto.Capabilities[c]?.Trim() ?? string.Empty;
            if (rawCap.Length == 0 ||
                char.IsDigit(rawCap[0]) ||
                rawCap[0] is '-' or '+' ||
                !Enum.TryParse(rawCap, ignoreCase: true, out NpcCapabilities cap) ||
                !Enum.IsDefined(cap))
            {
                throw new InvalidDataException($"Unknown NPC capability '{dto.Capabilities[c]}' on NPC '{dto.ArchetypeId}'.");
            }

            caps |= cap;
        }

        return caps;
    }
}
