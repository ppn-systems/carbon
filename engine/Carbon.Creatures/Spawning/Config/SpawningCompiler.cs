// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Creatures.Serialization;
using Carbon.Primitives.Validation;

namespace Carbon.Creatures.Spawning.Config;

/// <summary>Reads <c>spawning.json</c> and judges it. The document is its own settings, so it is given back as read.</summary>
public static class SpawningCompiler
{
    /// <summary>Spawning configuration document file name.</summary>
    public const string FileName = "spawning.json";

    private const string File = FileName;

    /// <summary>Parses and judges a <c>spawning.json</c> document.</summary>
    /// <exception cref="InvalidDataException">The document is refused; the message begins with its name.</exception>
    public static SpawningConfig LoadFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return Judge(RuleDocumentReader.Read(json, CreaturesJsonContext.Default.SpawningConfig, File));
    }

    /// <summary>Gives <paramref name="config"/> back when nothing in it is refused.</summary>
    internal static SpawningConfig Judge(SpawningConfig config)
    {
        SpawnerRules.Require(config);
        LevelCurveRules.Require(config);
        MonsterRankRules.Require(config.Ranks);
        SpawnTableRules.Require(config);
        return config;
    }

    /// <summary>The refusal of a value, told with the sentence that says what is wrong.</summary>
    internal static InvalidDataException Refuse(string sentence) => new($"{File}: {sentence}");

    /// <summary>The refusal of a <see langword="null"/> in a list, told with its place.</summary>
    internal static InvalidDataException RefuseNull(string place) => new($"{File} {place} is null.");

    internal static bool IsProbability(float value) => value is >= 0f and <= 1f;
}
