// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.Numerics;
using Silk.NET.OpenGL;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.ScreenshotTool;

/// <summary>
/// The page <c>anim_fall.bmp</c> of <c>--showcase</c>: a tree, a young tree, a bush and an ore from their last blow to the
/// end, then a tree with Reduce Motion and on Low. The hero stands to the left.
/// </summary>
internal static class PropFallFilmstrip
{
    private const float Zoom = 1.5f;
    private const float LabelWidth = 110f;
    private const float ColWidth = 146f;
    private const float FirstRowY = 46f;
    private const float RowHeight = 112f;
    private const float FrameDt = 1f / 120f;

    private static readonly Vector2 s_spot = new(1000f, 1000f);
    private static readonly float[] s_ages = [0f, 0.06f, 0.2f, 0.34f, 0.48f, 0.64f, 0.76f, 0.83f];

    private static readonly (MapPropKind Kind, TreeGrowthStage Stage, string Label, bool ReduceMotion, bool Low)[] s_rows =
    [
        (MapPropKind.OakTree, TreeGrowthStage.Mature, "Oak", false, false),
        (MapPropKind.PineTree, TreeGrowthStage.Young, "Young pine", false, false),
        (MapPropKind.Bush, TreeGrowthStage.Mature, "Bush", false, false),
        (MapPropKind.IronVein, TreeGrowthStage.Mature, "Iron vein", false, false),
        (MapPropKind.OakTree, TreeGrowthStage.Mature, "Oak\nReduce Motion", true, false),
        (MapPropKind.OakTree, TreeGrowthStage.Mature, "Oak\nLow", false, true),
    ];

    /// <summary>Renders the page.</summary>
    public static void Render(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string path)
    {
        window.Device.SetClearColor(new Vector4(0.07f, 0.09f, 0.12f, 1.0f));
        window.Device.Clear(ClearBufferMask.ColorBufferBit);
        PropChipColors colors = new(art);
        Matrix4x4 sheet = Matrix4x4.CreateScale(Zoom, Zoom, 1f) * ortho;
        geom.Begin(sheet);
        for (int row = 0; row < s_rows.Length; row++)
        {
            for (int col = 0; col < s_ages.Length; col++)
            {
                geom.FillRectangle(new RectangleF((LabelWidth + (col * ColWidth) + 2f) / Zoom, (FirstRowY + (row * RowHeight) + 2f) / Zoom, (ColWidth - 4f) / Zoom, (RowHeight - 4f) / Zoom), new ColorRgba(74, 120, 62, 255));
            }
        }

        geom.End();

        // Every cell draws the one prop at the one spot, moved there, so that all show the same tree.
        for (int row = 0; row < s_rows.Length; row++)
        {
            (MapPropKind kind, TreeGrowthStage stage, _, bool reduceMotion, bool low) = s_rows[row];
            for (int col = 0; col < s_ages.Length; col++)
            {
                Vector2 at = new((LabelWidth + (col * ColWidth) + (ColWidth * 0.36f)) / Zoom, (FirstRowY + (row * RowHeight) + (RowHeight * 0.82f)) / Zoom);
                Vector2 shift = at - s_spot;
                geom.Begin(Matrix4x4.CreateTranslation(shift.X, shift.Y, 0f) * sheet);
                Cell(geom, art, colors, s_spot, kind, stage, s_ages[col], reduceMotion, low);
                geom.End();
            }
        }

        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        ColorRgba black = new(0, 0, 0, 255);
        sprites.DrawOutlinedString(font, "LAST BLOW AT 0 MS, FROM THE LEFT", new Vector2(12f, 8f), new ColorRgba(250, 204, 21, 255), black, 1, 1.1f);
        for (int col = 0; col < s_ages.Length; col++)
        {
            string label = string.Create(CultureInfo.InvariantCulture, $"{s_ages[col] * 1000f:0} ms");
            sprites.DrawOutlinedString(font, label, new Vector2(LabelWidth + (col * ColWidth) + 8f, FirstRowY - 16f), new ColorRgba(125, 211, 252, 255), black, 1, 0.8f);
        }

        for (int row = 0; row < s_rows.Length; row++)
        {
            sprites.DrawOutlinedString(font, s_rows[row].Label, new Vector2(8f, FirstRowY + (row * RowHeight) + 48f), new ColorRgba(241, 245, 249, 255), black, 1, 0.8f);
        }

        sprites.End();
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, path);
    }

    private static void Cell(GeometryBatch geom, VectorArtLibrary art, PropChipColors colors, Vector2 at, MapPropKind kind, TreeGrowthStage stage, float t, bool reduceMotion, bool low)
    {
        float radius = MapProp.IsTree(kind) ? 16f : 9f;
        MapProp prop = MapProp.Create(kind, 0, 0, at.X, at.Y - 8f, radius, true, 0u, 0u) with { GrowthStage = stage };
        MapProp gone = prop with { Destructibility = prop.Destructibility with { CurrentDurability = 0f, IsDestroyed = true } };
        PropFallKind fall = MapProp.IsTree(kind)
            ? stage == TreeGrowthStage.Young ? PropFallKind.YoungTree : PropFallKind.Tree
            : prop.Category == PropCategory.Mineral ? PropFallKind.Rock : PropFallKind.Pressed;
        bool standing = !low && fall == PropFallKind.Rock && t < PropFallPose.EndSeconds(fall);
        if (!standing)
        {
            VectorPropRenderer.DrawGround(geom, in gone, art, Vector2.Zero);
        }

        if (low)
        {
            return;
        }

        PropFallPose pose = PropFallPose.Sample(fall, t, reduceMotion);
        if (pose.Opacity > 0f)
        {
            VectorPropRenderer.DrawFalling(geom, in prop, art, pose.Radians, pose.ScaleY, (byte)(255f * pose.Opacity));
        }

        if (reduceMotion)
        {
            return;
        }

        DebrisParticleEmitter debris = new();
        if (fall == PropFallKind.Rock)
        {
            debris.SpawnRubble(kind, prop.WorldPosition + new Vector2(0f, radius * 0.5f), PropFallPose.EndSeconds(fall), colors);
        }
        else if (fall == PropFallKind.Pressed)
        {
            debris.SpawnCells(prop.WorldPosition + new Vector2(0f, radius * 0.5f), 8, colors.Of(kind, 0), colors.Of(kind, 1), 0f, 7u);
        }

        float thud = PropFallPose.ThudSeconds(fall);
        bool landed = false;
        for (float time = 0f; time < t; time += FrameDt)
        {
            if (!landed && thud > 0f && time >= thud)
            {
                landed = true;
                Vector2 ground = prop.WorldPosition + new Vector2(0f, radius * 0.5f);
                Vector2 crown = ground + new Vector2(34f * (fall == PropFallKind.YoungTree ? 0.6f : 1f), 0f);
                debris.SpawnCells((ground + crown) * 0.5f, 12, new ColorRgba(200, 184, 148, 255), new ColorRgba(143, 127, 98, 255), 0f, 3u);
                debris.SpawnCells(crown, 10, colors.Of(kind, 0), colors.Of(kind, 1), 0f, 4u);
            }

            debris.Update(FrameDt);
        }

        debris.Draw(geom);
    }
}
