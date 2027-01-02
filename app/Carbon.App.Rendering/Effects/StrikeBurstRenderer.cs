// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Rendering.Effects.Sheets;
using Carbon.App.Rendering.Effects.Skills;
using Carbon.Creatures.Definitions;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.Effects;

/// <summary>
/// Draws the burst of a monster's strike (<see cref="StrikeBursts"/> picks it): the broken ground of a slam under the
/// bodies, and what leaves the hands or the bow over them.
/// </summary>
public static class StrikeBurstRenderer
{
    // Where a caster's hands are, as shares of its drawn height: this high, and this far ahead.
    private const float HandHeight = 0.45f;
    private const float HandForward = 0.35f;

    /// <summary>Draws what lies on the ground around <paramref name="feet"/>.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="feet">Where the figure stands.</param>
    /// <param name="attack">The announced attack.</param>
    /// <param name="reduceMotion">Whether effects hold one pose.</param>
    /// <param name="archetypeId">Who strikes; one with a ground of its own breaks it its own way.</param>
    public static void DrawGround(GeometryBatch batch, Vector2 feet, in AttackPhaseView attack, bool reduceMotion, ushort archetypeId = 0)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (StrikeBursts.Of(in attack, drawsBow: false) != StrikeBurst.Ground)
        {
            return;
        }

        if (archetypeId == RootFireKeeper.ArchetypeId)
        {
            float progress = attack.StrikeSeconds.GetValueOrDefault() / StrikeBursts.Seconds;
            KeeperSlamBurst.Draw(batch, feet, attack.AreaRadius, progress, reduceMotion);
            return;
        }

        PixelSurface surface = new(batch);
        CastFrame frame = Frame(feet, in attack, reduceMotion);
        MonsterAttackPainter.Slam(ref surface, in frame, SheetElements.Of(attack.VisualVfxId));
    }

    /// <summary>Draws what leaves the hands or the bow of a figure that stands on <paramref name="feet"/>.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="feet">Where the figure stands.</param>
    /// <param name="height">How high it is drawn.</param>
    /// <param name="attack">The announced attack.</param>
    /// <param name="drawsBow">Whether it has a bow to release.</param>
    /// <param name="reduceMotion">Whether effects hold one pose.</param>
    public static void DrawHands(GeometryBatch batch, Vector2 feet, float height, in AttackPhaseView attack, bool drawsBow, bool reduceMotion)
    {
        ArgumentNullException.ThrowIfNull(batch);
        StrikeBurst burst = StrikeBursts.Of(in attack, drawsBow);
        if (burst == StrikeBurst.Hands)
        {
            PixelSurface surface = new(batch);
            Vector2 aim = attack.Direction.LengthSquared() > 1e-4f ? Vector2.Normalize(attack.Direction) : Vector2.UnitY;
            CastFrame frame = Frame(feet + new Vector2(0f, -height * HandHeight) + (aim * (height * HandForward)), in attack, reduceMotion);
            MonsterAttackPainter.SpellCast(ref surface, in frame, SheetElements.Of(attack.VisualVfxId));
        }
        else if (burst == StrikeBurst.Bow)
        {
            PixelSurface surface = new(batch);
            CastFrame frame = Frame(feet, in attack, reduceMotion);
            WeaponReleasePainter.Bow(ref surface, in frame);
        }
    }

    private static CastFrame Frame(Vector2 origin, in AttackPhaseView attack, bool reduceMotion) =>
        CastFrame.Lasting(
            origin,
            attack.Direction,
            StrikeBursts.Seconds,
            attack.StrikeSeconds.GetValueOrDefault() / StrikeBursts.Seconds,
            reduceMotion,
            attack.AreaRadius);
}
