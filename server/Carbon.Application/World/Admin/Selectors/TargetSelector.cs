// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.Admin.Selectors;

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
             (creatureId.Length > this.TypeFilter.Length &&
              creatureId[creatureId.Length - this.TypeFilter.Length - 1] == '_' &&
              creatureId.AsSpan(creatureId.Length - this.TypeFilter.Length).Equals(this.TypeFilter.AsSpan(), StringComparison.OrdinalIgnoreCase)));
        bool matchesName = !string.IsNullOrEmpty(displayName) &&
            string.Equals(displayName, this.TypeFilter, StringComparison.OrdinalIgnoreCase);
        bool matched = isGenericMonster || matchesId || matchesName;
        return this.NegateType ? !matched : matched;
    }

    /// <summary>Parses a target selector token, returning <see langword="false"/> and an explanation on malformed syntax.</summary>
    public static bool TryParse(string? token, out TargetSelector? selector, out string? error) =>
        TargetSelectorParser.TryParse(token, out selector, out error);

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
}
