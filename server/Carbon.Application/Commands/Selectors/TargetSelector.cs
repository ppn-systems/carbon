// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.Application.Commands.Selectors;

/// <summary>
/// Parsed Minecraft-style entity/player selector (<c>@s</c>, <c>@p</c>, <c>@a</c>, <c>@r</c>, <c>@e</c>) with optional
/// bracketed filters (<c>type=</c>, <c>r=</c>, <c>rm=</c>, <c>distance=</c>, <c>limit=</c>, <c>c=</c>, <c>name=</c>).
/// </summary>
public sealed record TargetSelector(
    TargetSelectorKind Kind,
    string RawToken,
    string? TypeFilter = null,
    bool NegateType = false,
    float? MinDistanceTiles = null,
    float? MaxDistanceTiles = null,
    int? Limit = null,
    string? NameFilter = null,
    bool NegateName = false)
{
    /// <summary>Gets whether <paramref name="token"/> begins with the selector prefix <c>@</c>.</summary>
    public static bool LooksLikeSelector(string? token) =>
        !string.IsNullOrWhiteSpace(token) && token.AsSpan().TrimStart()[0] == '@';

    /// <summary>Gets the effective target cap when no explicit <c>limit=</c>/<c>c=</c> filter was supplied.</summary>
    public int EffectiveLimit => this.Limit ?? (this.Kind switch
    {
        TargetSelectorKind.Self or TargetSelectorKind.NearestPlayer or TargetSelectorKind.RandomPlayer => 1,
        TargetSelectorKind.AllPlayers or TargetSelectorKind.Entities or _ => int.MaxValue,
    });

    /// <summary>Gets whether this selector permits player entities to match.</summary>
    public bool AllowsPlayers
    {
        get
        {
            if (this.TypeFilter is null)
            {
                return true;
            }

            bool isPlayerType = string.Equals(this.TypeFilter, "player", StringComparison.OrdinalIgnoreCase);
            return this.NegateType ? !isPlayerType : isPlayerType;
        }
    }

    /// <summary>Gets whether this selector targets non-player entities (such as monsters).</summary>
    public bool AllowsNonPlayerEntities => this.Kind == TargetSelectorKind.Entities;

    /// <summary>Evaluates whether a player with <paramref name="name"/> at <paramref name="distanceTiles"/> matches filters.</summary>
    public bool MatchesPlayer(string name, float distanceTiles) =>
        this.AllowsPlayers &&
        this.MatchesDistance(distanceTiles) &&
        this.MatchesName(name);

    /// <summary>Evaluates whether a monster with <paramref name="creatureId"/>/<paramref name="displayName"/> matches filters.</summary>
    public bool MatchesMonster(string creatureId, string displayName, float distanceTiles)
    {
        if (!this.AllowsNonPlayerEntities || !this.MatchesDistance(distanceTiles))
        {
            return false;
        }

        if (!this.MatchesName(displayName))
        {
            return false;
        }

        if (this.TypeFilter is null)
        {
            return true;
        }

        bool isGenericMonster = string.Equals(this.TypeFilter, "monster", StringComparison.OrdinalIgnoreCase)
            || string.Equals(this.TypeFilter, "mob", StringComparison.OrdinalIgnoreCase)
            || string.Equals(this.TypeFilter, "hostile", StringComparison.OrdinalIgnoreCase);
        bool matchesId = !string.IsNullOrEmpty(creatureId) &&
            (string.Equals(creatureId, this.TypeFilter, StringComparison.OrdinalIgnoreCase) ||
             creatureId.EndsWith("_" + this.TypeFilter, StringComparison.OrdinalIgnoreCase));
        bool matchesName = !string.IsNullOrEmpty(displayName) &&
            string.Equals(displayName, this.TypeFilter, StringComparison.OrdinalIgnoreCase);
        bool matched = isGenericMonster || matchesId || matchesName;
        return this.NegateType ? !matched : matched;
    }

    /// <summary>Parses a target selector token, returning <see langword="false"/> and an explanation on malformed syntax.</summary>
    public static bool TryParse(string? token, out TargetSelector? selector, out string? error)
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

    private bool MatchesDistance(float distanceTiles)
    {
        if (this.MinDistanceTiles is { } min && distanceTiles < min)
        {
            return false;
        }

        if (this.MaxDistanceTiles is { } max && distanceTiles > max)
        {
            return false;
        }

        return true;
    }

    private bool MatchesName(string candidateName)
    {
        if (this.NameFilter is null)
        {
            return true;
        }

        bool eq = string.Equals(candidateName, this.NameFilter, StringComparison.OrdinalIgnoreCase);
        return this.NegateName ? !eq : eq;
    }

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
