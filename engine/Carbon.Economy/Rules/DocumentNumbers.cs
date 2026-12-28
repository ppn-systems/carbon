// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Text.Json.Nodes;

namespace Carbon.Economy.Rules;

/// <summary>Multiplies a number of a parsed document where it stands; a number that is not there stays away.</summary>
internal static class DocumentNumbers
{
    public static void Scale(JsonNode? owner, string key, double factor)
    {
        if (owner is JsonObject node && node[key] is JsonValue value && value.TryGetValue(out double number))
        {
            node[key] = JsonValue.Create(number * factor);
        }
    }

    /// <summary>Scales a whole number, rounded and never below <paramref name="floor"/>.</summary>
    public static void ScaleWhole(JsonNode? owner, string key, double factor, long floor = 0L)
    {
        if (owner is JsonObject node && node[key] is JsonValue value && value.TryGetValue(out double number))
        {
            node[key] = JsonValue.Create(Math.Max(floor, (long)Math.Round(number * factor, MidpointRounding.AwayFromZero)));
        }
    }
}
