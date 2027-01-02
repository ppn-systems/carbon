// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.World.Actors.Poses;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Characters;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Painting;
using Carbon.App.VectorArt.Rendering;
using Carbon.App.VectorArt.Rendering.Props;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Containers;
using Carbon.Maps.Data;

namespace Carbon.App.Rendering.Composition;

/// <summary>
/// The reflection in a crystal (prompt 477): the hero's own figure as it looks now, mirrored, small and faint in the
/// colour of the crystal, in the middle of it with its front pieces drawn over, and a moment behind. Now and then it
/// turns to the hero last. Drawn with the world, before the light. Allocation-free.
/// </summary>
internal static class ReflectionSign
{
    /// <summary>How far behind the hero the reflection is, in seconds.</summary>
    public const float Late = 0.9f;

    // How strong it shows, how far its colours go to the crystal's, how tall and how narrow it stands in the crystal.
    private const float Strength = 0.225f;
    private const float Tint = 0.75f;
    private const float Tall = 20f;
    private const float Narrow = 0.8f;

    // How high the eyes are, as a share of the figure.
    private const float Visor = 0.83f;

    // A piece of the art that reaches higher than this, in design units, stands behind the figure.
    private const float FrontHeight = 16f;

    // One in so many turns to the hero at its end, for this long.
    private const uint Turns = 3;
    private const float Turned = 1.2f;

    private static readonly ColorRgba s_crystal = new(0x8C, 0x6C, 0xD8, 0xFF);
    private static readonly ColorRgba s_visor = new(0xF0, 0xEA, 0xFF, 0xC8);

    /// <summary>Draws the figure in a crystal, and the front of the crystal over it.</summary>
    public static void Draw(
        GeometryBatch batch, in Sign sign, in MapProp crystal, HeroEcho echo, in FigureViews views, IVectorArtLibrary? art)
    {
        float shown = Math.Clamp(MathF.Min(sign.Age / 0.8f, (sign.Seconds - sign.Age) / 0.4f), 0f, 1f);
        if (shown <= 0f || art is null || !art.TryGetProp((byte)crystal.Type, out CompiledPropArt? propArt) ||
            !CharacterLookResolver.TryResolve(
                art, views.Profile.Races.Current, views.Profile.LocalPlayerLook, out CompiledVectorRig? rig, out CharacterPalette palette) ||
            rig is null)
        {
            return;
        }

        PropStance stance = PropStance.Of(in crystal, propArt);
        (Vector2 then, Vector2 facing, bool moving) = echo.Ago(Late);
        Vector2 middle = crystal.WorldPosition;
        Vector2 foot = middle + new Vector2(
            Math.Clamp((middle.X - then.X) * 0.03f, -3f, 3f), -(crystal.Type == MapPropKind.GeodeBoulder ? 7f : 3f) * stance.Scale);

        // Mirrored left to right; where it turns at the end, it turns to where the hero stands.
        bool turned = sign.Number % Turns == 0 && sign.Age > sign.Seconds - Turned;
        Vector2 looks = turned ? echo.Ago(0f).Position - middle : new Vector2(-facing.X, facing.Y);

        ItemSlot held = views.Inventory.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount
            ? views.Inventory.GetInventorySlot(views.Inventory.SelectedHotbarSlot)
            : ItemSlot.Empty;
        CompiledItemVectorArt? equipped = null;
        if (held.ItemId != 0U)
        {
            _ = art.TryGetItem(held.ItemId, out equipped);
        }

        int mark = batch.BeginVeil();
        VectorRigRenderer.DrawEntityRig(
            batch, rig, foot, DirectionExtensions.FromVector(looks), moving && !turned ? "walk" : "idle", sign.Age, false,
            Tall * stance.Scale, 0f, equipped, palette: palette,
            equipment: WornLoadout.Of(views.Inventory, (ushort)held.ItemId, held.UpgradeLevel, 0), art: art,
            opacity: Strength * shown, extraStretch: new Vector2(Narrow, 1f));
        batch.EndVeil(mark, float.MinValue, float.MaxValue, s_crystal, Tint);

        // The clearest of it is the visor; a figure seen from behind shows none.
        Direction8 way = DirectionExtensions.FromVector(looks);
        if (way is not (Direction8.North or Direction8.NorthEast or Direction8.NorthWest))
        {
            float aside = way is Direction8.East or Direction8.SouthEast ? 2f : way is Direction8.West or Direction8.SouthWest ? -2f : 0f;
            Vector2 eyes = foot + (new Vector2(aside * Narrow, -Tall * Visor) * stance.Scale);
            batch.FillRectangle(
                new RectangleF(eyes.X - (2.5f * stance.Scale), eyes.Y, 5f * stance.Scale, 1.5f * stance.Scale),
                new ColorRgba(s_visor.R, s_visor.G, s_visor.B, (byte)(s_visor.A * shown)));
        }

        DrawFront(batch, in crystal, in stance);
    }

    // The pieces painted after the last tall one stand before the figure: they are painted again, just as the prop was.
    private static void DrawFront(GeometryBatch batch, in MapProp crystal, in PropStance stance)
    {
        CompiledVectorShape[] shapes = stance.Body.Shapes;
        int front = shapes.Length;
        while (front > 0 && !ReachesAbove(in shapes[front - 1], FrontHeight))
        {
            front--;
        }

        BonePose pose = BonePose.Identity;
        pose.RotRad = ((VectorArtHash.Hash01(stance.Seed, 1) - 0.5f) * 0.08f) + stance.Lean;
        pose.TiltRadians = stance.Lean;
        Vector2 origin = stance.AboutFoot(crystal.WorldPosition, stance.Lean, 1f);
        ShapePlacement at = new(Vector2.Zero, in pose, origin, stance.ScaleX, stance.Scale);
        ShapeColouring colouring = new(0f, byte.MaxValue);
        ShapeListPainter.Draw(batch, shapes.AsSpan(front), in at, in colouring);
    }

    private static bool ReachesAbove(in CompiledVectorShape shape, float height)
    {
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        shape.Grow(ref min, ref max);
        return min.Y < -height;
    }
}
