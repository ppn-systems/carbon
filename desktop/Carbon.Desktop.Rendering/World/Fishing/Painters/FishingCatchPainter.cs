// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Rendering.World.Fishing.Painters;

/// <summary>
/// The catch, drawn from its item art: it breaks out of the water, arcs to the fisher shedding drops and is held up over
/// their head; a rare one glints.
/// </summary>
internal static class FishingCatchPainter
{
    /// <summary>The fish held up, in world units across.</summary>
    public const float HeldSize = 30f;

    /// <summary>How far above the fisher's feet the held fish's middle is.</summary>
    public const float HeldHeight = 42f;

    /// <summary>Gets how many world units across a fish of this size is held: a large one and a giant show it.</summary>
    public static float HeldAcross(FishSize size) => size switch
    {
        FishSize.Large => HeldSize * 1.3f,
        FishSize.Giant => HeldSize * 1.7f,
        FishSize.None or FishSize.Small or FishSize.Common or _ => HeldSize,
    };

    /// <summary>Gets how far above a fisher's position a held fish of this size reaches.</summary>
    public static float HeldTop(FishSize size) => HeldHeight - (HeldSize / 2f) + HeldAcross(size);

    private const float LeapSize = 18f;
    private const float Arc = 40f;
    private const float SettleSeconds = 0.18f;
    private const float Pop = 0.18f;
    private const int Drops = 5;

    private static readonly ColorRgba s_drop = new(200, 228, 255, 235);
    private static readonly ColorRgba s_glint = new(255, 244, 200, 255);

    /// <summary>Gets where the fish is <paramref name="p"/> (0 to 1) of its way from the water to above the head.</summary>
    public static Vector2 Leap(Vector2 water, Vector2 fisher, float p, FishSize size = FishSize.None)
    {
        p = Math.Clamp(p, 0f, 1f);
        Vector2 end = fisher - new Vector2(0f, HeldTop(size) - (HeldAcross(size) / 2f));
        return Vector2.Lerp(water, end, p) - new Vector2(0f, Arc * MathF.Sin(MathF.PI * p));
    }

    /// <summary>Gets the share of the leap a lift has done, negative while the fish is still under.</summary>
    public static float LeapShare(float progress) => (progress - CastStory.BreakShare) / (1f - CastStory.BreakShare);

    /// <summary>Draws the fish on its way to the fisher.</summary>
    public static void DrawLeap(GeometryBatch batch, CompiledItemVectorArt fish, in CastScene scene, Vector2 fisher, float share)
    {
        Vector2 at = Leap(scene.Water, fisher, share, scene.Size);
        // Nose first on the way up, level as it arrives.
        float turn = (fisher.X >= scene.Water.X ? 1f : -1f) * (1f - share) * -1.1f;
        VectorRigRenderer.DrawItemIcon(batch, fish, at, float.Lerp(LeapSize, HeldAcross(scene.Size), share), turn);
        if (batch.MinLineThickness <= 0f)
        {
            return;
        }

        float px = PixelGround.Pixel(batch);
        for (int i = 0; i < Drops; i++)
        {
            float behind = share - (0.09f * (i + 1));
            if (behind < 0f)
            {
                break;
            }

            Vector2 drop = Leap(scene.Water, fisher, behind, scene.Size) + new Vector2((i % 2 * 8f) - 4f, (share - behind) * 40f);
            PixelGround.Block(batch, px, (int)MathF.Round(drop.X / px), (int)MathF.Round(drop.Y / px), 1, 2, s_drop);
        }
    }

    /// <summary>Draws the fish held over the fisher's head.</summary>
    public static void DrawHeld(GeometryBatch batch, CompiledItemVectorArt fish, in CastScene scene, Vector2 fisher, ItemRarity rarity)
    {
        float age = scene.Beat.Age;
        float grow = scene.Still || age >= SettleSeconds ? 0f : MathF.Sin(MathF.PI * age / SettleSeconds) * Pop;
        // A bigger fish grows upward, clear of the head.
        float across = HeldAcross(scene.Size);
        Vector2 at = fisher - new Vector2(0f, HeldTop(scene.Size) - (across / 2f));
        VectorRigRenderer.DrawItemIcon(batch, fish, at, across * (1f + grow));
        if (rarity >= ItemRarity.Rare && !scene.Feel.ReduceFlashes && batch.MinLineThickness > 0f)
        {
            Glints(batch, at, scene.Still ? 0f : scene.Time);
        }
    }

    // Three small crosses that come and go in turn.
    private static void Glints(GeometryBatch batch, Vector2 centre, float time)
    {
        float px = PixelGround.Pixel(batch);
        ReadOnlySpan<Vector2> around = [new Vector2(-17f, -6f), new Vector2(15f, -12f), new Vector2(18f, 7f)];
        for (int i = 0; i < around.Length; i++)
        {
            float phase = ((time * 1.6f) + (i * 0.33f)) % 1f;
            int arm = time == 0f ? 1 : phase < 0.25f ? 1 : phase < 0.55f ? 2 : phase < 0.7f ? 1 : 0;
            if (arm == 0)
            {
                continue;
            }

            int x = (int)MathF.Round((centre.X + around[i].X) / px);
            int y = (int)MathF.Round((centre.Y + around[i].Y) / px);
            PixelGround.Block(batch, px, x - arm, y, (arm * 2) + 1, 1, s_glint);
            PixelGround.Block(batch, px, x, y - arm, 1, arm, s_glint);
            PixelGround.Block(batch, px, x, y + 1, 1, arm, s_glint);
        }
    }
}
