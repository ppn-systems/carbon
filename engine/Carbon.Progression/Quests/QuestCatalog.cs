// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Carbon.Primitives.Validation;
using Carbon.Progression.Serialization;

namespace Carbon.Progression.Quests;

/// <summary>The quest chain parsed from <c>quests.json</c> (ADR-107): the quests in the order they are done.</summary>
public sealed class QuestCatalog
{
    /// <summary>Config document base name without extension.</summary>
    public const string DocumentName = "quests";

    private const string EmbeddedResourceName = "Carbon.Progression.Config.quests.json";

    private readonly QuestDefinition[] _quests;

    private QuestCatalog(QuestDefinition[] quests) => _quests = quests;

    /// <summary>Gets the built-in chain parsed from the embedded <c>quests.json</c>.</summary>
    public static QuestCatalog Embedded { get; } = LoadEmbedded();

    /// <summary>Gets the number of quests.</summary>
    public int Count => _quests.Length;

    /// <summary>Gets the quest at <paramref name="index"/> of the chain.</summary>
    public QuestDefinition this[int index] => _quests[index];

    /// <summary>Gets the place of the quest <paramref name="id"/> in the chain, or -1 when the chain has no such quest.</summary>
    public int IndexOf(string? id)
    {
        for (int i = 0; i < _quests.Length; i++)
        {
            if (string.Equals(_quests[i].Id, id, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Loads the embedded <c>quests.json</c>.</summary>
    public static QuestCatalog LoadEmbedded()
    {
        using Stream stream = typeof(QuestCatalog).Assembly.GetManifestResourceStream(EmbeddedResourceName)
            ?? throw new InvalidDataException($"Missing embedded resource '{EmbeddedResourceName}'.");
        using StreamReader reader = new(stream, Encoding.UTF8);
        return LoadFromJson(reader.ReadToEnd());
    }

    /// <summary>Parses and validates a <c>quests.json</c> document. Targets are checked by the server against its catalogs.</summary>
    public static QuestCatalog LoadFromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        QuestCatalogDocument document = RuleDocumentReader.Read(json, ProgressionJsonContext.Default.QuestCatalogDocument, "quests.json", "quests.json: deserialized to null.");

        if (document.Quests.Count is 0 or > ushort.MaxValue)
        {
            throw Fail("must declare at least one quest");
        }

        QuestDefinition[] quests = new QuestDefinition[document.Quests.Count];
        HashSet<string> ids = new(StringComparer.Ordinal);
        HashSet<QuestChoice> choices = [];
        int level = 1;
        for (int i = 0; i < quests.Length; i++)
        {
            QuestDefinition quest = document.Quests[i];
            if (string.IsNullOrWhiteSpace(quest.Id) || !ids.Add(quest.Id))
            {
                throw Fail($"quest #{i} needs a unique id");
            }

            if (quest.Kind == QuestGoalKind.None || !Enum.IsDefined(quest.Kind))
            {
                throw Fail($"'{quest.Id}' has an unknown kind");
            }

            if (quest.Count < 1 || quest.Chapter < 1 || quest.Gold < 0L || quest.Xp < 0L)
            {
                throw Fail($"'{quest.Id}' needs a positive count and chapter, and a reward of 0 or more");
            }

            if (quest.RecommendedLevel < level)
            {
                throw Fail($"'{quest.Id}' needs a recommended level of {level} or more, as the quests before it");
            }

            level = quest.RecommendedLevel;
            if (quest.Scene.Length > 0 && !IsLowerSnake(quest.Scene))
            {
                throw Fail($"'{quest.Id}' needs a lower_snake scene id");
            }

            if (!Enum.IsDefined(quest.Choice) || (quest.Choice != QuestChoice.None && (!choices.Add(quest.Choice) || quest.CanSkip)))
            {
                throw Fail($"'{quest.Id}' needs a known choice that no other quest asks, and may then not be one that is skipped");
            }

            foreach (QuestRewardItem item in quest.Items)
            {
                if (string.IsNullOrWhiteSpace(item.Item) || item.Count < 1)
                {
                    throw Fail($"'{quest.Id}' has a reward item without a code or quantity");
                }
            }

            quests[i] = quest;
        }

        return new QuestCatalog(quests);
    }

    private static bool IsLowerSnake(string id)
    {
        foreach (char c in id)
        {
            if (c != '_' && !char.IsAsciiLetterLower(c) && !char.IsAsciiDigit(c))
            {
                return false;
            }
        }

        return true;
    }

    private static InvalidDataException Fail(string message) => new($"quests.json: {message}.");
}
