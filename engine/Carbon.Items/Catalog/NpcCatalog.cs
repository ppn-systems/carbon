// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Carbon.Items.Serialization;

namespace Carbon.Items.Catalog;

/// <summary>
/// Data-driven catalog of friendly NPC archetypes parsed from <c>npcs.json</c> (ADR-069).
/// </summary>
public sealed class NpcCatalog
{
    /// <summary>Config document base name without extension.</summary>
    public const string DocumentName = "npcs";

    private const string EmbeddedResourceName = "Carbon.Items.Config.npcs.json";

    private readonly NpcArchetypeSpec[] _specs;
    private readonly Dictionary<ushort, NpcArchetypeSpec> _byId;

    private NpcCatalog(NpcArchetypeSpec[] specs)
    {
        _specs = specs;
        _byId = new Dictionary<ushort, NpcArchetypeSpec>(specs.Length);
        for (int i = 0; i < specs.Length; i++)
        {
            _byId[specs[i].ArchetypeId] = specs[i];
        }
    }

    /// <summary>Gets the immutable built-in catalog parsed from embedded <c>npcs.json</c>.</summary>
    public static NpcCatalog Embedded { get; } = LoadEmbedded();

    /// <summary>Gets all registered NPC specs.</summary>
    public ReadOnlySpan<NpcArchetypeSpec> All => _specs;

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
        NpcCatalogDocument doc = JsonSerializer.Deserialize(json, ItemsJsonContext.Default.NpcCatalogDocument)
            ?? throw new InvalidDataException("npcs.json deserialized to null.");
        if (doc.Npcs.Count == 0)
        {
            throw new InvalidDataException("npcs.json must declare at least one NPC.");
        }

        NpcArchetypeSpec[] specs = new NpcArchetypeSpec[doc.Npcs.Count];
        HashSet<ushort> seen = [];
        for (int i = 0; i < doc.Npcs.Count; i++)
        {
            NpcDefinitionDto dto = doc.Npcs[i];
            if (dto.ArchetypeId == 0 || string.IsNullOrWhiteSpace(dto.Name))
            {
                throw new InvalidDataException($"NPC entry #{i} must specify positive archetypeId and non-empty name.");
            }

            if (!seen.Add(dto.ArchetypeId))
            {
                throw new InvalidDataException($"Duplicate NPC archetypeId '{dto.ArchetypeId}' in npcs.json.");
            }

            NpcCapabilities caps = NpcCapabilities.None;
            for (int c = 0; c < dto.Capabilities.Count; c++)
            {
                if (!Enum.TryParse(dto.Capabilities[c], ignoreCase: true, out NpcCapabilities cap))
                {
                    throw new InvalidDataException($"Unknown NPC capability '{dto.Capabilities[c]}' on NPC '{dto.ArchetypeId}'.");
                }

                caps |= cap;
            }

            specs[i] = new NpcArchetypeSpec(
                dto.ArchetypeId,
                dto.Name,
                (byte)Math.Clamp(dto.Level, 1, byte.MaxValue),
                MathF.Max(1f, dto.Radius),
                caps);
        }

        return new NpcCatalog(specs);
    }
}
