// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Contracts.Social;

namespace Carbon.Application.Chat;

/// <summary>
/// Chat tuning from the server-only <c>chat.json</c> (ADR-058): line length, the Nearby radius, the per-player rate limits,
/// the mute escalation and the masked word list. Missing fields keep their defaults.
/// </summary>
public sealed record ChatRules
{
    /// <summary>Gets the longest line accepted, in UTF-16 code units after cleaning (never above the wire limit).</summary>
    public int MaxTextLength { get; init; } = ChatLimits.MaxTextLength;

    /// <summary>Gets the Nearby channel radius in world units.</summary>
    public float NearbyRadius { get; init; } = 640f;

    /// <summary>Gets the diamonds one World line costs (0 = free), charged only when the line goes out.</summary>
    public int WorldFeeDiamonds { get; init; } = 1;

    /// <summary>Gets the rate limit shared by every channel.</summary>
    public ChatRateLimit AllChannels { get; init; } = new(5, 10f);

    /// <summary>Gets the extra rate limit of the World channel.</summary>
    public ChatRateLimit World { get; init; } = new(1, 5f);

    /// <summary>Gets how many refused lines within <see cref="ViolationWindowSeconds"/> start a mute.</summary>
    public int ViolationsBeforeMute { get; init; } = 3;

    /// <summary>Gets the window in which refused lines count towards a mute.</summary>
    public float ViolationWindowSeconds { get; init; } = 30f;

    /// <summary>Gets the mute length of each escalation step, in seconds; repeat offenders climb one step per mute.</summary>
    public IReadOnlyList<float> MuteStepsSeconds { get; init; } = [30f, 120f, 600f, 3600f];

    /// <summary>Gets how long after a mute ends without a new one the escalation starts over.</summary>
    public float MuteResetSeconds { get; init; } = 3600f;

    /// <summary>Gets the words masked with asterisks.</summary>
    public IReadOnlyList<string> MaskedWords { get; init; } = [];

    /// <summary>Loads <paramref name="path"/>, or the defaults when the file does not exist.</summary>
    /// <param name="path">Path of <c>chat.json</c>.</param>
    /// <returns>The rules.</returns>
    public static ChatRules LoadFromFileOrDefault(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return File.Exists(path) ? Parse(File.ReadAllText(path)) : new ChatRules();
    }

    /// <summary>Parses a <c>chat.json</c> document.</summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>The rules.</returns>
    /// <exception cref="InvalidDataException">A value is out of range.</exception>
    public static ChatRules Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        ChatRules defaults = new();
        ChatRules rules = new()
        {
            MaxTextLength = Math.Min(ChatLimits.MaxTextLength, ReadInt(root, "maxTextLength", defaults.MaxTextLength)),
            NearbyRadius = ReadFloat(root, "nearbyRadius", defaults.NearbyRadius),
            WorldFeeDiamonds = ReadInt(root, "worldFeeDiamonds", defaults.WorldFeeDiamonds),
            AllChannels = ReadLimit(root, "allChannels", defaults.AllChannels),
            World = ReadLimit(root, "world", defaults.World),
            ViolationsBeforeMute = ReadInt(root, "violationsBeforeMute", defaults.ViolationsBeforeMute),
            ViolationWindowSeconds = ReadFloat(root, "violationWindowSeconds", defaults.ViolationWindowSeconds),
            MuteStepsSeconds = ReadFloats(root, "muteStepsSeconds") ?? defaults.MuteStepsSeconds,
            MuteResetSeconds = ReadFloat(root, "muteResetSeconds", defaults.MuteResetSeconds),
            MaskedWords = ReadStrings(root, "maskedWords") ?? defaults.MaskedWords,
        };

        if (rules.MaxTextLength <= 0 || rules.NearbyRadius <= 0f || rules.ViolationsBeforeMute <= 0 ||
            rules.ViolationWindowSeconds <= 0f || rules.MuteStepsSeconds.Count == 0 || rules.MuteResetSeconds < 0f ||
            rules.WorldFeeDiamonds is < 0 or > ushort.MaxValue)
        {
            throw new InvalidDataException("chat.json: lengths, radius, violation counts and mute steps must be positive; worldFeeDiamonds 0 to 65535.");
        }

        return rules;
    }

    private static ChatRateLimit ReadLimit(JsonElement root, string name, ChatRateLimit fallback)
    {
        if (!root.TryGetProperty(name, out JsonElement e))
        {
            return fallback;
        }

        ChatRateLimit limit = new(ReadInt(e, "messages", fallback.Messages), ReadFloat(e, "seconds", fallback.Seconds));
        return limit.Messages > 0 && limit.Seconds > 0f
            ? limit
            : throw new InvalidDataException($"chat.json: {name} needs messages > 0 and seconds > 0.");
    }

    private static int ReadInt(JsonElement e, string name, int fallback) =>
        e.TryGetProperty(name, out JsonElement v) ? v.GetInt32() : fallback;

    private static float ReadFloat(JsonElement e, string name, float fallback) =>
        e.TryGetProperty(name, out JsonElement v) ? v.GetSingle() : fallback;

    private static float[]? ReadFloats(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out JsonElement arr))
        {
            return null;
        }

        float[] values = new float[arr.GetArrayLength()];
        int i = 0;
        foreach (JsonElement item in arr.EnumerateArray())
        {
            values[i++] = item.GetSingle();
        }

        return values;
    }

    private static string[]? ReadStrings(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out JsonElement arr))
        {
            return null;
        }

        List<string> values = new(arr.GetArrayLength());
        foreach (JsonElement item in arr.EnumerateArray())
        {
            string? word = item.GetString();
            if (!string.IsNullOrWhiteSpace(word))
            {
                values.Add(word.Trim());
            }
        }

        return [.. values];
    }
}
