// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Carbon.Progression.Serialization;

namespace Carbon.Progression.Achievements;

/// <summary>The validated, immutable achievement list compiled from <c>resources/config/achievements.json</c> (ADR-108).</summary>
public sealed class AchievementCatalog
{
    /// <summary>The config document name.</summary>
    public const string DocumentName = "achievements";

    private const string EmbeddedResourceName = "Carbon.Progression.Config.achievements.json";

    private static readonly Lazy<AchievementCatalog> s_embedded = new(LoadEmbedded);

    private readonly AchievementDefinition[] _achievements;
    private readonly AchievementDefinition[][] _byCounter;
    private readonly FrozenDictionary<string, int> _indexById;
    private readonly FrozenDictionary<string, AchievementDefinition> _byTitle;

    private AchievementCatalog(AchievementDefinition[] achievements)
    {
        _achievements = achievements;
        Dictionary<string, int> ids = new(StringComparer.Ordinal);
        Dictionary<string, AchievementDefinition> titles = new(StringComparer.Ordinal);
        List<AchievementDefinition>[] byCounter = new List<AchievementDefinition>[CounterCount];
        for (int i = 0; i < byCounter.Length; i++)
        {
            byCounter[i] = [];
        }

        for (int i = 0; i < achievements.Length; i++)
        {
            AchievementDefinition definition = achievements[i];
            if (!IsId(definition.Id) || !ids.TryAdd(definition.Id, i))
            {
                throw new InvalidDataException($"achievements.json: id '{definition.Id}' is not lower_snake or is used twice.");
            }

            if (definition.Goal == 0U || (int)definition.Counter >= CounterCount || !Enum.IsDefined(definition.Group))
            {
                throw new InvalidDataException($"achievements.json: '{definition.Id}' needs a group, a counter and a goal above 0.");
            }

            if (definition.Title.Length > 0 && (!IsId(definition.Title) || !titles.TryAdd(definition.Title, definition)))
            {
                throw new InvalidDataException($"achievements.json: title '{definition.Title}' is not lower_snake or is granted twice.");
            }

            byCounter[(int)definition.Counter].Add(definition);
        }

        _indexById = ids.ToFrozenDictionary(StringComparer.Ordinal);
        _byTitle = titles.ToFrozenDictionary(StringComparer.Ordinal);
        _byCounter = new AchievementDefinition[CounterCount][];
        for (int i = 0; i < CounterCount; i++)
        {
            _byCounter[i] = [.. byCounter[i]];
        }
    }

    /// <summary>Gets the shipped copy, loaded once.</summary>
    public static AchievementCatalog Embedded => s_embedded.Value;

    /// <summary>The number of counters.</summary>
    public static int CounterCount { get; } = Enum.GetValues<AchievementCounter>().Length;

    /// <summary>Gets every achievement in document order.</summary>
    public IReadOnlyList<AchievementDefinition> Achievements => _achievements;

    /// <summary>Gets the achievements counted by <paramref name="counter"/>.</summary>
    public ReadOnlySpan<AchievementDefinition> For(AchievementCounter counter) => _byCounter[(int)counter];

    /// <summary>Gets the position of an achievement, or -1 when the id is unknown.</summary>
    public int IndexOf(string id) => _indexById.TryGetValue(id, out int index) ? index : -1;

    /// <summary>Gets the achievement that grants a title.</summary>
    public bool TryGetByTitle(string titleId, out AchievementDefinition? definition) => _byTitle.TryGetValue(titleId, out definition);

    /// <summary>Loads the shipped copy built into the assembly.</summary>
    public static AchievementCatalog LoadEmbedded()
    {
        using Stream stream = typeof(AchievementCatalog).Assembly.GetManifestResourceStream(EmbeddedResourceName)
            ?? throw new InvalidDataException($"Missing embedded resource '{EmbeddedResourceName}'.");
        using StreamReader reader = new(stream, Encoding.UTF8);
        return LoadFromJson(reader.ReadToEnd());
    }

    /// <summary>Parses and validates an <c>achievements.json</c> document.</summary>
    public static AchievementCatalog LoadFromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        AchievementDocument document;
        try
        {
            document = JsonSerializer.Deserialize(json, ProgressionJsonContext.Default.AchievementDocument)
                ?? throw new InvalidDataException("achievements.json is empty.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"achievements.json is not valid: {ex.Message}", ex);
        }

        return new AchievementCatalog(document.Achievements);
    }

    private static bool IsId(string id)
    {
        if (id.Length is 0 or > 32)
        {
            return false;
        }

        for (int i = 0; i < id.Length; i++)
        {
            if (id[i] is not ((>= 'a' and <= 'z') or (>= '0' and <= '9') or '_'))
            {
                return false;
            }
        }

        return true;
    }
}
