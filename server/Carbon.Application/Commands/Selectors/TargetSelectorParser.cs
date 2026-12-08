// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.Application.Commands.Selectors;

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

        TargetSelectorKind kind;
        switch (char.ToLowerInvariant(trimmed[1]))
        {
            case 's':
                kind = TargetSelectorKind.Self;
                break;
            case 'p':
                kind = TargetSelectorKind.NearestPlayer;
                break;
            case 'a':
                kind = TargetSelectorKind.AllPlayers;
                break;
            case 'r':
                kind = TargetSelectorKind.RandomPlayer;
                break;
            case 'e':
                kind = TargetSelectorKind.Entities;
                break;
            default:
                error = trimmed[..2];
                return false;
        }

        if (trimmed.Length == 2)
        {
            selector = new TargetSelector(kind, trimmed);
            return true;
        }

        if (trimmed[2] != '[' || trimmed[^1] != ']')
        {
            error = trimmed;
            return false;
        }

        string body = trimmed[3..^1].Trim();
        if (body.Length == 0)
        {
            selector = new TargetSelector(kind, trimmed);
            return true;
        }

        string? typeFilter = null;
        bool negateType = false;
        float? minDist = null;
        float? maxDist = null;
        int? limit = null;
        string? nameFilter = null;
        bool negateName = false;

        string[] pairs = body.Split(',', StringSplitOptions.TrimEntries);
        for (int i = 0; i < pairs.Length; i++)
        {
            string entry = pairs[i];
            if (entry.Length == 0)
            {
                error = trimmed;
                return false;
            }

            int eq = entry.IndexOf('=', StringComparison.Ordinal);
            if (eq <= 0 || eq == entry.Length - 1)
            {
                error = entry;
                return false;
            }

            string key = entry[..eq].Trim().ToLowerInvariant();
            string rawVal = entry[(eq + 1)..].Trim();

            switch (key)
            {
                case "type":
                    if (!TryParseNegatableFilter(rawVal, ref typeFilter, ref negateType))
                    {
                        error = entry;
                        return false;
                    }

                    break;
                case "name":
                    if (!TryParseNegatableFilter(rawVal, ref nameFilter, ref negateName))
                    {
                        error = entry;
                        return false;
                    }

                    break;
                case "r":
                    if (!TryParseNonNegativeFloat(rawVal, out float maxR))
                    {
                        error = entry;
                        return false;
                    }

                    maxDist = maxDist is { } curMaxR ? MathF.Min(curMaxR, maxR) : maxR;
                    break;
                case "rm":
                    if (!TryParseNonNegativeFloat(rawVal, out float minRm))
                    {
                        error = entry;
                        return false;
                    }

                    minDist = minDist is { } curMinRm ? MathF.Max(curMinRm, minRm) : minRm;
                    break;
                case "distance":
                    if (!TryParseDistanceRange(rawVal, out float? rangeMin, out float? rangeMax))
                    {
                        error = entry;
                        return false;
                    }

                    if (rangeMin is { } rMin)
                    {
                        minDist = minDist is { } curMinD ? MathF.Max(curMinD, rMin) : rMin;
                    }

                    if (rangeMax is { } rMax)
                    {
                        maxDist = maxDist is { } curMaxD ? MathF.Min(curMaxD, rMax) : rMax;
                    }

                    break;
                case "limit":
                case "c":
                    if (!int.TryParse(rawVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out int lim) || lim <= 0)
                    {
                        error = entry;
                        return false;
                    }

                    limit = limit is { } curLim ? Math.Min(curLim, lim) : lim;
                    break;
                default:
                    error = key;
                    return false;
            }
        }

        if (minDist.HasValue && maxDist.HasValue && minDist.Value > maxDist.Value)
        {
            error = trimmed;
            return false;
        }

        selector = new TargetSelector(kind, trimmed, typeFilter, negateType, minDist, maxDist, limit, nameFilter, negateName);
        return true;
    }

    private static bool TryParseNegatableFilter(string rawVal, ref string? existing, ref bool negate)
    {
        if (existing is not null)
        {
            return false;
        }

        bool hasBang = rawVal[0] == '!';
        string clean = (hasBang ? rawVal[1..] : rawVal).Trim();
        if (clean.Length == 0)
        {
            return false;
        }

        negate = hasBang;
        existing = clean;
        return true;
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
            if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float radius) ||
                !float.IsFinite(radius) || radius < 0f)
            {
                return false;
            }

            max = radius;
            return true;
        }

        string left = raw[..dots].Trim();
        string right = raw[(dots + 2)..].Trim();
        if (left.Length == 0 && right.Length == 0)
        {
            return false;
        }

        if (left.Length > 0)
        {
            if (!float.TryParse(left, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ||
                !float.IsFinite(v) || v < 0f)
            {
                return false;
            }

            min = v;
        }

        if (right.Length > 0)
        {
            if (!float.TryParse(right, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ||
                !float.IsFinite(v) || v < 0f)
            {
                return false;
            }

            max = v;
        }

        return !min.HasValue || !max.HasValue || min.Value <= max.Value;
    }
}
