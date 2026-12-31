// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building.Beds;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Rendering.World.Actors.Poses;

/// <summary>Draws a figure that lies in a bed: along it, its head on the pillow and the blanket over its body.</summary>
internal static class SleeperPainter
{
    /// <summary>The clip of a figure that lies straight on its back with its eyes shut.</summary>
    public const string Clip = "abed";

    // Where the art of the bed lays a head, from the middle of the bed to its head end, in world units of a tile of 32.
    private const float PillowFromMiddle = 18.5f;

    // The middle of a head above the feet, in the design units of the person rigs.
    private const float HeadAboveFeet = 26.8f;

    // The letters rise from this far below the middle of the head, for they start above the point given.
    private const float SignsBelowHead = 12f;

    // How far into lying down the blanket starts to come over the figure.
    private const float CoverFrom = 0.5f;

    /// <summary>Gets where the head of whoever lies in <paramref name="rest"/>'s bed rests.</summary>
    public static Vector2 Pillow(in RestPicture rest, float tileSize) =>
        rest.BedCentre(tileSize) + Vector2.Transform(new Vector2(0f, -PillowFromMiddle * tileSize / 32f), Matrix3x2.CreateRotation(Angle(rest.Bed.Rotation)));

    /// <summary>Draws the letters of sleep rising from the pillow once the sleeper lies still.</summary>
    public static void DrawSigns(GeometryBatch batch, in RestPicture rest, float tileSize, float time)
    {
        if (rest.Settle >= 1f && rest.Mode != RestMode.None)
        {
            ActorFeedbackRenderer.DrawRestFeedback(batch, Pillow(in rest, tileSize) + new Vector2(0f, SignsBelowHead), rest.Mode, time);
        }
    }

    /// <summary>
    /// Draws the figure between where its body stands and its place in the bed, as far as it has settled, then the blanket
    /// over it.
    /// </summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="art">The art of figures and of the bed.</param>
    /// <param name="rig">The rig of the sleeper.</param>
    /// <param name="palette">The colours of the sleeper's look.</param>
    /// <param name="rest">The rest, which is in a bed.</param>
    /// <param name="bodyFoot">Where the feet of the body are, beside the bed.</param>
    /// <param name="tileSize">The size of a tile.</param>
    /// <param name="time">The clock of the breathing; zero holds it still.</param>
    public static void Draw(
        GeometryBatch batch,
        IVectorArtLibrary art,
        CompiledVectorRig rig,
        CharacterPalette palette,
        in RestPicture rest,
        Vector2 bodyFoot,
        float tileSize,
        float time)
    {
        float settled = rest.Eased;
        float angle = Angle(rest.Bed.Rotation);
        float headHeight = HeadAboveFeet * rig.WorldHeight / rig.DesignHeight;
        Vector2 inBed = Pillow(in rest, tileSize) + Vector2.Transform(new Vector2(0f, headHeight), Matrix3x2.CreateRotation(angle));
        VectorRigRenderer.DrawEntityRig(
            batch,
            rig,
            Vector2.Lerp(bodyFoot, inBed, settled),
            Direction8.South,
            Clip,
            time,
            isNormalized: false,
            palette: palette,
            art: art,
            tilt: angle * settled);
        DrawCover(batch, art, in rest, tileSize, Math.Clamp((settled - CoverFrom) / (1f - CoverFrom), 0f, 1f));
    }

    private static void DrawCover(GeometryBatch batch, IVectorArtLibrary art, in RestPicture rest, float tileSize, float share)
    {
        if (share <= 0f || !art.TryGetStructure((byte)StructureKind.WoodBed, out CompiledStructureArt? bed) || bed.CoverShapes.Length == 0)
        {
            return;
        }

        StructureDrawing drawing = StructureDrawing.Of(bed, rest.Bed.Rotation, StructureCategory.Furniture, open: false);
        BedPlace place = rest.Bed;
        Vector2 origin = new(place.AnchorX * tileSize, place.AnchorY * tileSize);
        FootprintArt.DrawTurned(batch, bed.CoverShapes, in drawing, origin, tileSize, (byte)(share * 255f));
    }

    // The turn of the bed from head-north, taking the short way round.
    private static float Angle(StructureRotation rotation) =>
        ((int)rotation & 3) == 3 ? -MathF.PI / 2f : ((int)rotation & 3) * (MathF.PI / 2f);
}
