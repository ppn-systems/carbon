// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.App.Abstractions.World.Exploration;

/// <summary>
/// How uneasy the underworld is for the hero: a value that creeps up far from a way up, in the dark, alone and in a long
/// quiet, and falls fast by a way up, a fire or other players. For the eye and ear alone: nothing in the world reads it.
/// Pure and allocation-free; <see langword="default"/> is no dread at all.
/// </summary>
/// <param name="Level">The dread, from 0 to 1.</param>
/// <param name="Quiet">The seconds since anything happened.</param>
public readonly record struct Dread(float Level, float Quiet)
{
    /// <summary>Within this many tiles of a way up the dread lets go.</summary>
    public const float AscentReach = 8f;

    /// <summary>From this many tiles on, a way up is as far as it can be.</summary>
    public const float FarTiles = 220f;

    /// <summary>After this many seconds without anything happening, the quiet weighs as much as it can.</summary>
    public const float LongQuiet = 240f;

    /// <summary>The seconds the dread takes to rise from nothing to its height.</summary>
    public const float RiseSeconds = 150f;

    /// <summary>The seconds the dread takes to fall from its height to nothing.</summary>
    public const float FallSeconds = 8f;

    // What being below weighs by itself, and what distance, darkness, solitude and quiet add. Together 1.
    private const float BelowShare = 0.15f;
    private const float FarShare = 0.35f;
    private const float DarkShare = 0.25f;
    private const float AloneShare = 0.1f;
    private const float QuietShare = 0.15f;

    // What is left of the dread beside a fire, and beside other players.
    private const float ByFireLeft = 0.2f;
    private const float CompanyLeft = 0.5f;

    /// <summary>Gets the dread <paramref name="seconds"/> later, in the surroundings given.</summary>
    /// <remarks>Outside the underworld it is gone at once. In a fight it is held as it is.</remarks>
    public Dread After(in DreadSurroundings around, float seconds)
    {
        if (!around.Underworld)
        {
            return default;
        }

        float passed = Math.Max(0f, seconds);
        if (around.InFight)
        {
            return new Dread(this.Level, 0f);
        }

        float quiet = around.Happened || around.Company ? 0f : Math.Min(LongQuiet, this.Quiet + passed);
        float sought = SoughtIn(in around, quiet);
        float level = sought > this.Level
            ? Math.Min(sought, this.Level + (passed / RiseSeconds))
            : Math.Max(sought, this.Level - (passed / FallSeconds));
        return new Dread(level, quiet);
    }

    // Where the dread would come to rest if nothing changed.
    private static float SoughtIn(in DreadSurroundings around, float quiet)
    {
        if (around.AscentTiles <= AscentReach)
        {
            return 0f;
        }

        float far = Math.Clamp((around.AscentTiles - AscentReach) / (FarTiles - AscentReach), 0f, 1f);
        float dark = 1f - Math.Clamp(around.Light, 0f, 1f);
        float sought = BelowShare + (FarShare * far) + (DarkShare * dark) + (around.Company ? 0f : AloneShare) +
            (QuietShare * (quiet / LongQuiet));
        sought *= around.ByFire ? ByFireLeft : 1f;
        sought *= around.Company ? CompanyLeft : 1f;
        return Math.Clamp(sought, 0f, 1f);
    }
}
