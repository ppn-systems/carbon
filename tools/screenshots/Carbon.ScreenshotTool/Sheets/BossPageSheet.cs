// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Sheets;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.States;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>A world boss page: one row per boss showing its views, attack (telegraph and shipped effect), hurt, death and enrage.</summary>
internal sealed class BossPageSheet(BossEntry[] bosses, string title, string file) : IShowcaseSheet
{
    private const float FirstColX = 84f;
    private const float ColWidth = 159f;
    private const float Top = 66f;

    public void Draw(SheetSurface surface)
    {
        surface.Clear(new Vector4(0.06f, 0.08f, 0.11f, 1.0f));
        float rowHeight = (surface.Height - Top) / bosses.Length;
        this.DrawRows(surface, rowHeight);
        this.DrawSignatureEffects(surface, rowHeight, additivePass: false);
        this.DrawSignatureEffects(surface, rowHeight, additivePass: true);
        this.DrawLabels(surface, rowHeight);
        surface.Save(file);
    }

    private static float FootY(int row, float rowHeight) => Top + ((row + 1) * rowHeight) - 22f;

    private void DrawRows(SheetSurface surface, float rowHeight)
    {
        GeometryBatch geom = surface.Geometry;
        geom.Begin(surface.Screen);
        for (int row = 0; row < bosses.Length; row++)
        {
            float top = Top + (row * rowHeight);
            geom.FillRectangle(new RectangleF(10f, top + 2f, surface.Width - 20f, rowHeight - 6f), new ColorRgba(17, 23, 33, 255));
        }

        for (int row = 0; row < bosses.Length; row++)
        {
            if (!surface.Art.TryGetMonster(bosses[row].ArchetypeId, out CompiledVectorRig? rig))
            {
                continue;
            }

            for (int col = 0; col < BossCells.Columns.Length; col++)
            {
                Vector2 foot = new(FirstColX + (col * ColWidth), FootY(row, rowHeight));
                geom.FillCircle(foot, 26f, new ColorRgba(0, 0, 0, 80), 18);
                BossCells.Draw(geom, rig, col, foot, in bosses[row]);
            }
        }

        geom.End();
    }

    private void DrawLabels(SheetSurface surface, float rowHeight)
    {
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        surface.Label(title, new Vector2(20f, 14f), SheetColours.Gold, 1.25f);
        for (int col = 0; col < BossCells.Columns.Length; col++)
        {
            surface.CentredLabel(BossCells.Columns[col], FirstColX + (col * ColWidth), 44f, SheetColours.Cyan, 0.85f);
        }

        for (int row = 0; row < bosses.Length; row++)
        {
            BossEntry boss = bosses[row];
            float top = Top + (row * rowHeight);
            surface.Label(boss.Name, new Vector2(18f, top + 6f), SheetColours.White, 0.95f);
            surface.Label($"Lair: {boss.Lair}   Drop: {boss.Drop}", new Vector2(220f, top + 8f), SheetColours.Gold, 0.8f);
        }

        surface.Sprites.End();
    }

    private void DrawSignatureEffects(SheetSurface surface, float rowHeight, bool additivePass)
    {
        SpriteBatch sprites = surface.Sprites;
        sprites.Begin(DepthSortMode.Immediate, additivePass ? BlendState.Additive : BlendState.NonPremultiplied, transformMatrix: surface.Screen);
        for (int row = 0; row < bosses.Length; row++)
        {
            BossEntry boss = bosses[row];
            if (!surface.Vfx.TryLoad(boss.Blow.Vfx, pixelArt: false, out SpriteVfxLibrary.LoadedClip? clip) || clip.DefaultAdditive != additivePass ||
                !surface.Art.TryGetMonster(boss.ArchetypeId, out _))
            {
                continue;
            }

            Vector2 foot = new(FirstColX + (4 * ColWidth), FootY(row, rowHeight));
            Vector2 impact = BossCells.SignatureTarget(foot, boss.Blow.Kind, BossCells.SheetRadius(in boss));
            RectangleF src = clip.Frames[clip.Frames.Length / 2];
            float scale = MathF.Min(1.6f, 120f / MathF.Max(1f, src.Width));
            sprites.Draw(clip.Texture, impact, src, ColorRgba.White, 0f, clip.Origin, new Vector2(scale, scale), 0f);
        }

        sprites.End();
    }
}
