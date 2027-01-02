// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Sockets;

namespace Carbon.Items.Containers;

/// <summary>
/// One gem of a kind and a level, as the byte a socket stores. Levels 1 to 3 are <c>kind * 3 + level</c> (1..36), as saves
/// hold them; levels 4 and 5 follow after them, <c>36 + kind * 2 + level - 3</c> (37..60, ADR-226). <c>default</c> (0) is no
/// gem, and neither is 255. Which item a gem is stands in <c>gems.json</c> (<see cref="GemCatalog.ItemOf"/>, ADR-198).
/// </summary>
/// <param name="Code">Gem code; 0 or a value above <see cref="MaxCode"/> is no gem.</param>
public readonly record struct Gem(byte Code)
{
    /// <summary>Levels per kind.</summary>
    public const int Levels = 5;

    /// <summary>Number of kinds.</summary>
    public const int Kinds = 12;

    /// <summary>The largest valid code.</summary>
    public const byte MaxCode = Kinds * Levels;

    // The levels ADR-093 numbered, and where their codes end. Saves hold them, so neither ever moves.
    private const int FirstLevels = 3;
    private const int FirstMax = Kinds * FirstLevels;
    private const int LaterLevels = Levels - FirstLevels;

    /// <summary>Gets a value indicating whether this is a gem.</summary>
    public bool IsValid => this.Code is > 0 and <= MaxCode;

    /// <summary>Gets the kind; meaningful only when <see cref="IsValid"/>.</summary>
    public GemKind Kind => (GemKind)(this.Code <= FirstMax ? (this.Code - 1) / FirstLevels : (this.Code - FirstMax - 1) / LaterLevels);

    /// <summary>Gets the level <c>1..5</c>; 0 for no gem.</summary>
    public int Level => !this.IsValid ? 0
        : this.Code <= FirstMax ? ((this.Code - 1) % FirstLevels) + 1
        : ((this.Code - FirstMax - 1) % LaterLevels) + FirstLevels + 1;

    /// <summary>Gets the gem of <paramref name="kind"/> at <paramref name="level"/>, or <c>default</c> out of range.</summary>
    /// <param name="kind">Kind.</param>
    /// <param name="level">Level <c>1..5</c>.</param>
    /// <returns>The gem.</returns>
    public static Gem Of(GemKind kind, int level)
    {
        if ((uint)kind >= Kinds || level is < 1 or > Levels)
        {
            return default;
        }

        int code = level <= FirstLevels ? ((int)kind * FirstLevels) + level : FirstMax + ((int)kind * LaterLevels) + level - FirstLevels;
        return new Gem((byte)code);
    }
}
