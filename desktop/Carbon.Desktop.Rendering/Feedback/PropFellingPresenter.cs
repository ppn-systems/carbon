// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Maps.Building;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>
/// Sees what a last blow destroys off the screen: a tree topples and lands with its dust, sound and shake, a rock stands a
/// moment and breaks, a bush is pressed flat. Its logs and ore are held until then.
/// </summary>
internal sealed class PropFellingPresenter(DebrisParticleEmitter debris, PropChipColors colors, LootDropTracker loot, ImpactPresenter swing)
{
    private const float ThudTrauma = 0.18f;
    private const float ThudTraumaUnits = 192f;
    private const float FallenCrownUnits = 34f;

    // Tree falls share the loot tracker's notes with monster deaths; the high bit keeps their ids apart.
    private static readonly ulong s_felled = 1UL << 63;

    private readonly FallingProps _falls = new();

    /// <summary>Gets or sets the audio sink told when a tree comes down, or <see langword="null"/>.</summary>
    public IWorldSoundSink? SoundSink { get; set; }

    /// <summary>Gets the props that are gone from the map and still on their way out of the picture.</summary>
    public FallingProps Falls => _falls;

    /// <summary>Lets <paramref name="seconds"/> pass for what is on its way out.</summary>
    public void Age(float seconds) => _falls.Update(seconds);

    /// <summary>Raises the dust, sound and shake of every tree that has just met the ground.</summary>
    public void Land(IWorldTerrainView terrain, ImpactFeelOptions feel)
    {
        while (_falls.TryTakeThud(out FallingProp landed))
        {
            this.Thud(in landed, terrain, feel);
        }
    }

    /// <summary>Forgets everything, as on entering another world.</summary>
    public void Clear() => _falls.Clear();

    /// <summary>Plays the fall of a tree with the blow itself, for when nothing is shown falling (Low).</summary>
    public void HearAtTheBlow(in PropImpactEvent impact)
    {
        if (impact.IsDestroyed && KindOf(impact.Previous) is PropFallKind.Tree or PropFallKind.YoungTree)
        {
            this.SoundSink?.OnTreeLanded(impact.Previous.WorldPosition);
        }
    }

    /// <summary>
    /// Takes what a last blow has destroyed. The map has let go of it already: it is held in the picture until the blade
    /// arrives, and then leaves.
    /// </summary>
    public void Fell(in PropImpactEvent impact, bool own, float wait, IWorldTerrainView terrain, float animTime, ImpactFeelOptions feel, bool low)
    {
        MapProp prop = impact.Previous;
        if (impact.Category == PropCategory.Structure || KindOf(in prop) is not PropFallKind kind)
        {
            return;
        }

        // Low shows the stump at once: nothing leaves the picture.
        if (low)
        {
            return;
        }

        bool tree = PropFallPose.ThudSeconds(kind) > 0f;

        Vector2 fromStriker = own ? prop.WorldPosition - terrain.LocalPlayerInterpolatedPosition : Vector2.Zero;
        BuildingGrid buildings = terrain.ChunkWorld.Buildings;
        bool wallLeft = buildings.IsSolidAt(impact.TileX - 1, impact.TileY) || buildings.IsSolidAt(impact.TileX - 2, impact.TileY);
        bool wallRight = buildings.IsSolidAt(impact.TileX + 1, impact.TileY) || buildings.IsSolidAt(impact.TileX + 2, impact.TileY);
        uint hash = unchecked((uint)((impact.TileX * 73856093) ^ (impact.TileY * 19349663)));
        int side = FallingProps.SideFor(fromStriker, wallLeft, wallRight, hash);
        _falls.Add(in prop, impact.TileX, impact.TileY, kind, side, -wait);

        if (tree || kind == PropFallKind.Rock)
        {
            // The logs start their arc when the tree meets the ground, the ore when the rock breaks.
            float gives = tree ? PropFallPose.ThudSeconds(kind) : PropFallPose.EndSeconds(kind);
            loot.NoteDeath(s_felled | (ulong)PropImpactPresenter.Key(impact.TileX, impact.TileY), prop.WorldPosition, animTime + wait + gives);
        }

        if (feel.ReduceMotion)
        {
            return;
        }

        switch (kind)
        {
            case PropFallKind.Rock:
                debris.SpawnRubble(prop.Type, GroundOf(in prop), wait + PropFallPose.EndSeconds(kind), colors);
                break;
            case PropFallKind.Pressed:
                debris.SpawnCells(GroundOf(in prop), 8, colors.Of(prop.Type, 0), colors.Of(prop.Type, 1), wait, hash);
                break;
            case PropFallKind.Tree:
            case PropFallKind.YoungTree:
            default:
                this.DropLeavesAlongTheFall(in prop, kind, side, wait, hash);
                break;
        }
    }

    // One leaf cell for each step of the topple, from where the crown is then.
    private void DropLeavesAlongTheFall(in MapProp prop, PropFallKind kind, int side, float wait, uint hash)
    {
        float stretch = PropFallPose.ThudSeconds(kind) / PropFallPose.ThudSeconds(PropFallKind.Tree);
        for (int step = 1; step <= PropFallPose.ToppleSteps; step++)
        {
            float t = (PropFallPose.CrackSeconds + (step * PropFallPose.PictureSeconds)) * stretch;
            float radians = PropFallPose.Sample(kind, t, reduceMotion: false).Radians;
            float reach = -prop.CanopyOffsetY * (kind == PropFallKind.YoungTree ? VectorPropRenderer.YoungTreeScale : 1f);
            Vector2 under = GroundOf(in prop) + new Vector2(side * MathF.Sin(radians) * reach, 0f);
            debris.SpawnCells(under, 1, colors.Of(prop.Type, step), colors.Of(prop.Type, 0), wait + t, hash + (uint)step, height: MathF.Cos(radians) * reach);
        }
    }

    private void Thud(in FallingProp fallen, IWorldTerrainView terrain, ImpactFeelOptions feel)
    {
        Vector2 foot = GroundOf(fallen.Prop);
        Vector2 crown = foot + new Vector2(fallen.Side * FallenCrownUnits * (fallen.Kind == PropFallKind.YoungTree ? VectorPropRenderer.YoungTreeScale : 1f), 0f);
        this.SoundSink?.OnTreeLanded(crown);
        if (feel.ReduceMotion)
        {
            return;
        }

        uint seed = unchecked((uint)((fallen.TileX * 73856093) ^ fallen.TileY));
        debris.SpawnDust((foot + crown) * 0.5f, 12, 0f, seed);
        debris.SpawnCells(crown, 10, colors.Of(fallen.Prop.Type, 0), colors.Of(fallen.Prop.Type, 1), 0f, seed + 1U);
        if (feel.ScreenShake && Vector2.DistanceSquared(terrain.LocalPlayerInterpolatedPosition, foot) <= ThudTraumaUnits * ThudTraumaUnits)
        {
            swing.AddTrauma(ThudTrauma);
        }
    }

    // The ground line under a prop's middle, where its dust, chunks and leaves come down.
    internal static Vector2 GroundOf(in MapProp prop) => prop.WorldPosition + new Vector2(0f, prop.Radius * 0.5f);

    private static PropFallKind? KindOf(in MapProp prop)
    {
        if (prop.Type == MapPropKind.None)
        {
            return null;
        }

        if (MapProp.IsTree(prop.Type))
        {
            return prop.GrowthStage switch
            {
                TreeGrowthStage.Mature => PropFallKind.Tree,
                TreeGrowthStage.Young => PropFallKind.YoungTree,
                TreeGrowthStage.Sapling or TreeGrowthStage.Stump or _ => null,
            };
        }

        return prop.Category == PropCategory.Mineral ? PropFallKind.Rock : PropFallKind.Pressed;
    }
}
