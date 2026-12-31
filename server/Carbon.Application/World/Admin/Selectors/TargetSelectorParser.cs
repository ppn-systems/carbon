// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.Application.World.Admin.Selectors;

/// <summary>
/// Parses Minecraft-style <see cref="TargetSelector"/> syntax and bracketed filter predicates (SRP).
/// </summary>
internal static class TargetSelectorParser
{
    internal static bool TryParse(string? token, out TargetSelector? selector, out string? error)
    {
        selector = null;
        error = null;
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        string trimmed = token.Trim();
        if (trimmed[0] != '@' || trimmed.Length < 2)
        {
            return false;
        }

        if (!TryReadKind(trimmed[1], out TargetSelectorKind kind))
        {
            error = trimmed[..2];
            return false;
        }

        return TryApplyFilters(new TargetSelector(kind, trimmed), out selector, out error);
    }

    private static bool TryReadKind(char letter, out TargetSelectorKind kind)
    {
        TargetSelectorKind? read = char.ToLowerInvariant(letter) switch
        {
            's' => TargetSelectorKind.Self,
            'p' => TargetSelectorKind.NearestPlayer,
            'a' => TargetSelectorKind.AllPlayers,
            'r' => TargetSelectorKind.RandomPlayer,
            'e' => TargetSelectorKind.Entities,
            _ => null,
        };
        kind = read.GetValueOrDefault();
        return read.HasValue;
    }

    private static bool TryApplyFilters(TargetSelector bare, out TargetSelector? selector, out string? error)
    {
        selector = null;
        error = null;
        string token = bare.RawToken;
        if (token.Length == 2)
        {
            selector = bare;
            return true;
        }

        if (token[2] != '[' || token[^1] != ']')
        {
            error = token;
            return false;
        }

        string body = token[3..^1].Trim();
        if (body.Length == 0)
        {
            selector = bare;
            return true;
        }

        TargetSelector filtered = bare;
        foreach (string entry in body.Split(',', StringSplitOptions.TrimEntries))
        {
            if (!TryApplyFilter(ref filtered, entry, out error))
            {
                return false;
            }
        }

        if (filtered.MinDistanceTiles > filtered.MaxDistanceTiles)
        {
            error = token;
            return false;
        }

        selector = filtered;
        return true;
    }

    private static bool TryApplyFilter(ref TargetSelector selector, string entry, out string? error)
    {
        error = null;
        if (entry.Length == 0)
        {
            error = selector.RawToken;
            return false;
        }

        int eq = entry.IndexOf('=', StringComparison.Ordinal);
        if (eq <= 0 || eq == entry.Length - 1)
        {
            error = entry;
            return false;
        }

        string key = entry[..eq].Trim().ToLowerInvariant();
        string value = entry[(eq + 1)..].Trim();
        TargetSelector? applied;
        switch (key)
        {
            case "type":
                applied = WithType(selector, value);
                break;
            case "name":
                applied = WithName(selector, value);
                break;
            case "r":
                applied = WithMaxRadius(selector, value);
                break;
            case "rm":
                applied = WithMinRadius(selector, value);
                break;
            case "distance":
                applied = WithDistance(selector, value);
                break;
            case "limit":
            case "c":
                applied = WithLimit(selector, value);
                break;
            default:
                error = key;
                return false;
        }

        if (applied is null)
        {
            error = entry;
            return false;
        }

        selector = applied;
        return true;
    }

    private static TargetSelector? WithType(TargetSelector selector, string value) =>
        selector.TypeFilter is null && TryReadNegatable(value, out string text, out bool negated)
            ? selector with { TypeFilter = text, NegateType = negated }
            : null;

    private static TargetSelector? WithName(TargetSelector selector, string value) =>
        selector.NameFilter is null && TryReadNegatable(value, out string text, out bool negated)
            ? selector with { NameFilter = text, NegateName = negated }
            : null;

    private static TargetSelector? WithMaxRadius(TargetSelector selector, string value) =>
        TryParseNonNegativeFloat(value, out float radius) ? Narrow(selector, null, radius) : null;

    private static TargetSelector? WithMinRadius(TargetSelector selector, string value) =>
        TryParseNonNegativeFloat(value, out float radius) ? Narrow(selector, radius, null) : null;

    private static TargetSelector? WithDistance(TargetSelector selector, string value) =>
        TryParseDistanceRange(value, out float? min, out float? max) ? Narrow(selector, min, max) : null;

    private static TargetSelector? WithLimit(TargetSelector selector, string value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int limit) && limit > 0
            ? selector with { Limit = Math.Min(selector.Limit ?? limit, limit) }
            : null;

    private static TargetSelector Narrow(TargetSelector selector, float? min, float? max) => selector with
    {
        MinDistanceTiles = selector.MinDistanceTiles is { } currentMin && min is { } nextMin
            ? MathF.Max(currentMin, nextMin)
            : selector.MinDistanceTiles ?? min,
        MaxDistanceTiles = selector.MaxDistanceTiles is { } currentMax && max is { } nextMax
            ? MathF.Min(currentMax, nextMax)
            : selector.MaxDistanceTiles ?? max,
    };

    private static bool TryReadNegatable(string value, out string text, out bool negated)
    {
        negated = value[0] == '!';
        text = (negated ? value[1..] : value).Trim();
        return text.Length > 0;
    }

    private static bool TryParseNonNegativeFloat(string rawVal, out float value) =>
        float.TryParse(rawVal, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
        float.IsFinite(value) &&
        value >= 0f;

    private static bool TryParseDistanceRange(string raw, out float? min, out float? max)
    {
        min = null;
        max = null;
        int dots = raw.IndexOf("..", StringComparison.Ordinal);
        if (dots < 0)
        {
            return TryReadBound(raw, out max);
        }

        string left = raw[..dots].Trim();
        string right = raw[(dots + 2)..].Trim();
        if (left.Length == 0 && right.Length == 0)
        {
            return false;
        }

        return TryReadOpenBound(left, out min) && TryReadOpenBound(right, out max) && !(min > max);
    }

    private static bool TryReadOpenBound(string text, out float? bound)
    {
        bound = null;
        return text.Length == 0 || TryReadBound(text, out bound);
    }

    private static bool TryReadBound(string text, out float? bound)
    {
        bool read = TryParseNonNegativeFloat(text, out float value);
        bound = read ? value : null;
        return read;
    }
}
