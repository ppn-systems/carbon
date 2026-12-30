// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Sockets;

namespace Carbon.Items.Containers;

/// <summary>
/// One gem of a kind and a level, as the byte a socket stores: <c>kind * 3 + level</c> (1..36). <c>default</c> (0) is no
/// gem, and neither is 255. Which item a gem is stands in <c>gems.json</c> (<see cref="GemCatalog.ItemOf"/>, ADR-198).
/// </summary>
/// <param name="Code">Gem code; 0 or a value above <see cref="MaxCode"/> is no gem.</param>
public readonly record struct Gem(byte Code)
{
    /// <summary>Levels per kind.</summary>
    public const int Levels = 3;

    /// <summary>Number of kinds.</summary>
    public const int Kinds = 12;

    /// <summary>The largest valid code.</summary>
    public const byte MaxCode = Kinds * Levels;

    /// <summary>Gets a value indicating whether this is a gem.</summary>
    public bool IsValid => this.Code is > 0 and <= MaxCode;

    /// <summary>Gets the kind; meaningful only when <see cref="IsValid"/>.</summary>
    public GemKind Kind => (GemKind)((this.Code - 1) / Levels);

    /// <summary>Gets the level <c>1..3</c>; 0 for no gem.</summary>
    public int Level => this.IsValid ? ((this.Code - 1) % Levels) + 1 : 0;

    /// <summary>Gets the gem of <paramref name="kind"/> at <paramref name="level"/>, or <c>default</c> out of range.</summary>
    /// <param name="kind">Kind.</param>
    /// <param name="level">Level <c>1..3</c>.</param>
    /// <returns>The gem.</returns>
    public static Gem Of(GemKind kind, int level) =>
        (uint)kind < Kinds && level is >= 1 and <= Levels ? new Gem((byte)(((int)kind * Levels) + level)) : default;
}
