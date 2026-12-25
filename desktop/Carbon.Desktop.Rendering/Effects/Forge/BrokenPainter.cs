// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>Broken: the item bursts into pieces of its own picture, which stay where they fall, with smoke and an ember.</summary>
internal static class BrokenPainter
{
    /// <summary>Seconds the whole item still stands after the blow.</summary>
    public const float BreaksAt = 0.04f;

    public static void Paint(in SmithScene scene, ItemPieces pieces)
    {
        float time = scene.Time;
        if (time <= BreaksAt)
        {
            scene.PaintItem(new HeatShade(1f));
            return;
        }

        float heat = 0.75f * (1f - SmithMath.Share(time, 0.1f, 0.9f));
        float alpha = 1f - SmithMath.Share(time, 1.4f, 1.6f);
        StageCanvas canvas = scene.Canvas;
        SmokePainter.Paint(in scene, SmithAnchors.CentreColumn, SmithAnchors.AnvilTop - 4, time - BreaksAt, 1.1f, 1.1f);
        for (int i = 0; i < pieces.Count; i++)
        {
            ItemPieces.Piece piece = pieces[i];
            SmithAnchors at = scene.At;
            (int x, int y) = scene.Style.ReduceMotion
                ? (Math.Sign(at.ItemColumn + piece.Left + piece.Right - at.ItemColumn - SmithAnchors.CentreColumn), i % 2 == 0 ? 0 : -1)
                : PieceFlight.Offset(i, in piece, in at, canvas.Columns, time - BreaksAt);
            ItemCellPainter.Paint(
                in canvas, scene.Item, at.ItemColumn + x, at.ItemRow + y, default, new PieceShade(pieces, i, heat, alpha));
        }
    }

    public static void PaintOver(in SmithScene scene)
    {
        if (scene.Time <= BreaksAt)
        {
            return;
        }

        SparkPainter.Paint(in scene, scene.Time - BreaksAt, 404, 18, 1.25f, ForgePalette.FireCore, ForgePalette.Fire);
        PaintEmber(in scene);
    }

    // One last ember on the anvil, breathing out.
    private static void PaintEmber(in SmithScene scene)
    {
        float share = SmithMath.Share(scene.Time, 0.5f, 1.55f);
        if (share <= 0f || share >= 1f)
        {
            return;
        }

        bool bright = scene.Style.ReduceFlashes || (int)(share * 9f) % 2 == 0;
        int column = SmithAnchors.ImpactColumn - 3;
        int row = SmithAnchors.AnvilTop - 1;
        StageCanvas canvas = scene.Canvas;
        canvas.Disk(column, row, 4, 3, SmithMath.Fade(ForgePalette.Fire.WithAlpha(48), 1f - share));
        canvas.Fill(column - 1, row, 3, 1, SmithMath.Fade(ForgePalette.Ember, 1f - (share * share)));
        canvas.Dot(column, row, SmithMath.Fade(bright ? ForgePalette.FireCore : ForgePalette.Fire, 1f - (share * share)));
    }
}

/// <summary>Only the cells of one piece, its broken edges still hot.</summary>
internal readonly struct PieceShade : ICellShade
{
    private readonly ItemPieces _pieces;
    private readonly int _index;
    private readonly float _heat;
    private readonly float _alpha;

    public PieceShade(ItemPieces pieces, int index, float heat, float alpha)
    {
        _pieces = pieces;
        _index = index;
        _heat = heat;
        _alpha = alpha;
    }

    public ColorRgba Shade(ItemCells cells, int column, int row, CellKind kind, ColorRgba color)
    {
        if (_pieces.OwnerAt(column, row) != _index)
        {
            return default;
        }

        bool broken = this.IsBreak(column - 1, row) || this.IsBreak(column + 1, row) || this.IsBreak(column, row - 1) || this.IsBreak(column, row + 1);
        ColorRgba shown = broken && kind == CellKind.Body
            ? SmithMath.Blend(color, ForgePalette.Fire, _heat)
            : color;
        return SmithMath.Fade(shown, _alpha);
    }

    private bool IsBreak(int column, int row)
    {
        int other = _pieces.OwnerAt(column, row);
        return other >= 0 && other != _index;
    }
}
