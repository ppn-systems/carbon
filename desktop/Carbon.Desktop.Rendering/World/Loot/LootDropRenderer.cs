// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Rendering.World.Loot;

/// <summary>
/// Draws a drop on the ground. The rarer it is the more it shows: nothing but a sparkle, then a ring, then a beam of
/// light that grows taller, with motes and for a legendary a turning star. A drop reserved for someone else is grey.
/// </summary>
internal static class LootDropRenderer
{
    private const float ItemSize = 24f; // 16 art pixels: a sword and an axe are told apart on the grass
    private const float CurrencySize = 18f;
    private const float RestLift = 4f;
    private const float MarksBelow = 4f; // the marks on the ground lie this far under the drop's position
    private const float ShadowRadius = 10f;
    private const float BeamRise = 12f; // the beam leaves from the upper half of the item, so the item never covers it
    private const float RingRadius = 14f;
    private const float SparklePeriod = 2.5f;
    private const float SparkleSeconds = 0.3f;
    private const float StarStepSeconds = 0.25f;
    private const byte LockedAlpha = 105;

    private static readonly ColorRgba s_locked = new(148, 163, 184, 120);
    private static readonly ColorRgba s_legendaryCore = new(255, 241, 194);
    private static readonly ColorRgba s_shadow = new(10, 14, 23);

    // Alpha of the four steps of a beam, from the ground up.
    private static readonly byte[] s_beamAlpha = [110, 75, 45, 20];

    /// <summary>The rarity a drop is drawn with; coins and diamonds are common.</summary>
    public static ItemRarity RarityOf(ItemRules rules, in RemoteEntityView remote) =>
        remote.LootCurrency == LootCurrency.None && rules.ItemCatalog.TryGet(remote.ArchetypeId, out ItemCatalogEntry? entry)
            ? entry.Rarity
            : ItemRarity.Common;

    /// <summary>Size of the beam of a rarity in world units; zero for one without a beam.</summary>
    public static (float Width, float Height) BeamOf(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Rare => (4f, 18f),
        ItemRarity.Epic => (6f, 28f),
        ItemRarity.Legendary => (8f, 40f),
        ItemRarity.Common or ItemRarity.Uncommon or _ => (0f, 0f),
    };

    /// <summary>Gets the y in world units of the top of a drop's icon as it is drawn in <paramref name="pose"/>.</summary>
    public static float IconTop(in RemoteEntityView remote, in LootPose pose, bool plain) =>
        remote.Position.Y + pose.Offset.Y - RestLift - (SizeOf(in remote) * 0.5f) - (PiecesOf(in remote, plain) > 1 ? LootHeap.Rise : 0f);

    /// <summary>The marks on the ground under a drop: its shadow, the ring of its rarity and the legendary star.</summary>
    public static void DrawGround(GeometryBatch batch, in RemoteEntityView remote, in LootLook look)
    {
        Vector2 ground = remote.Position + new Vector2(look.Pose.Offset.X, MarksBelow);
        float lift = Math.Clamp(-look.Pose.Offset.Y / LootMotion.ArcHeight, 0f, 1f);
        float shrink = 1f - (0.45f * lift);
        byte alpha = (byte)((remote.IsLootLocked ? 55f : 110f) * shrink);
        PixelGround.Disk(batch, ground, ShadowRadius * shrink, ShadowRadius * shrink * PixelGround.Flatten, s_shadow.WithAlpha(alpha));
        if (!look.Pose.Landed)
        {
            return;
        }

        if (remote.IsLootLocked)
        {
            PixelGround.Ring(batch, ground, RingRadius, RingRadius * PixelGround.Flatten, s_locked);
            return;
        }

        if (look.Rarity == ItemRarity.Common)
        {
            return;
        }

        ColorRgba color = RarityPalette.Of(look.Rarity);
        PixelGround.Disk(batch, ground, RingRadius, RingRadius * PixelGround.Flatten, color.WithAlpha(45));
        PixelGround.Ring(batch, ground, RingRadius, RingRadius * PixelGround.Flatten, color.WithAlpha(225));
        if (look.Rarity == ItemRarity.Legendary && !look.Plain)
        {
            DrawStar(batch, ground, color, look.ReduceMotion ? 0 : (int)(look.Time / StarStepSeconds) & 1);
        }
    }

    /// <summary>The drop itself: its beam, the item, and what glints or rises around it.</summary>
    public static void Draw(GeometryBatch batch, IVectorArtLibrary? art, in RemoteEntityView remote, in LootLook look)
    {
        byte alpha = remote.IsLootLocked ? LockedAlpha : (byte)255;
        Vector2 at = remote.Position + look.Pose.Offset + new Vector2(0f, -RestLift);
        float px = PixelGround.Pixel(batch);

        (float width, float height) = BeamOf(look.Rarity);
        bool beam = height > 0f && !remote.IsLootLocked && look.Pose.Beam > 0f;
        Vector2 foot = remote.Position + new Vector2(0f, MarksBelow);
        if (beam)
        {
            DrawBeam(batch, px, foot - new Vector2(0f, BeamRise), width, height * look.Pose.Beam, look);
        }

        CompiledItemVectorArt? lootArt = null;
        bool hasArt = art is not null && remote.LootCurrency switch
        {
            LootCurrency.Gold => art.TryGetUiIcon("coin", out lootArt),
            LootCurrency.Diamond => art.TryGetUiIcon("diamond", out lootArt),
            LootCurrency.None or _ => art.TryGetItem(remote.ArchetypeId, out lootArt),
        };
        if (!hasArt || lootArt is null)
        {
            PixelGround.Disk(batch, at, 8f, 8f, new ColorRgba(250, 204, 21, alpha));
            return;
        }

        float size = SizeOf(in remote);
        // Prompt #19: a forged drop shows its sheen and an enchanted one its aura (packed EnchantGlow), as in the bag.
        float stroke = batch.MinLineThickness > 0f ? batch.MinLineThickness : 1f;
        GraphicsQuality fx = look.Plain || batch.MinLineThickness <= 0f ? GraphicsQuality.Low : GraphicsQuality.Medium;
        EnchantGlow glow = remote.IsLootLocked ? EnchantGlow.None : EnchantGlow.Unpack(remote.WeaponEnchantLines);
        Vector2 orbit = new(size * 0.55f, size * 0.4f);
        int shown = PiecesOf(in remote, look.Plain);
        for (int behind = shown - 2; behind >= 0; behind--)
        {
            // The pieces behind carry no aura: one stack, one glow.
            ForgeSheen.Draw(batch, lootArt, at + LootHeap.Behind(behind), size / 20f, 0f, remote.WeaponUpgradeLevel, stroke, look.Time, GraphicsQuality.Low, alpha, hasAura: true);
        }

        EnchantAura.DrawBehind(batch, lootArt, at, size / 20f, 0f, glow, stroke, orbit, look.Time, fx);
        ForgeSheen.Draw(batch, lootArt, at, size / 20f, 0f, remote.WeaponUpgradeLevel, stroke, look.Time, look.ReduceFlashes ? GraphicsQuality.Low : fx, alpha, glow.Lines > 0);
        EnchantAura.DrawInFront(batch, at, glow, stroke, orbit, look.Time, fx);

        if (beam && !look.Plain)
        {
            DrawMotes(batch, px, foot, height * look.Pose.Beam, remote.NetworkId, look);
        }

        if (look.Rarity == ItemRarity.Common && !remote.IsLootLocked && look.Pose.Landed)
        {
            DrawSparkle(batch, px, at + new Vector2(size * 0.28f, -size * 0.28f), remote.NetworkId, look);
        }
    }

    // Asked by the drawing and by the name over it.
    private static int PiecesOf(in RemoteEntityView remote, bool plain) =>
        remote.LootCurrency == LootCurrency.None ? LootHeap.Shown(remote.LootCount, plain) : 1;

    private static float SizeOf(in RemoteEntityView remote) => remote.LootCurrency == LootCurrency.None ? ItemSize : CurrencySize;

    private static void DrawBeam(GeometryBatch batch, float px, Vector2 foot, float width, float height, in LootLook look)
    {
        ColorRgba color = RarityPalette.Of(look.Rarity);
        int columns = Math.Max(2, (int)MathF.Round(width / px));
        int rows = Math.Max(1, (int)MathF.Round(height / px));
        int left = (int)MathF.Round((foot.X / px) - (columns * 0.5f));
        int bottom = (int)MathF.Round(foot.Y / px);
        if (look.Plain)
        {
            PixelGround.Block(batch, px, left, bottom - rows, columns, rows, color.WithAlpha(s_beamAlpha[1]));
            return;
        }

        int steps = s_beamAlpha.Length;
        for (int step = 0; step < steps; step++)
        {
            int from = rows * step / steps;
            int to = rows * (step + 1) / steps;
            if (to > from)
            {
                PixelGround.Block(batch, px, left, bottom - to, columns, to - from, color.WithAlpha(s_beamAlpha[step]));
                // A narrow core keeps the light readable on pale ground; a legendary one burns pale gold.
                int core = Math.Max(1, columns / 3);
                ColorRgba heart = look.Rarity == ItemRarity.Legendary ? s_legendaryCore : color;
                int strength = look.Rarity == ItemRarity.Legendary ? 2 : 1;
                PixelGround.Block(batch, px, left + ((columns - core) / 2), bottom - to, core, to - from, heart.WithAlpha((byte)Math.Min(255, s_beamAlpha[step] * strength)));
            }
        }
    }

    private static void DrawMotes(GeometryBatch batch, float px, Vector2 foot, float height, ulong seed, in LootLook look)
    {
        int count = look.Rarity switch
        {
            ItemRarity.Epic => 3,
            ItemRarity.Legendary => 6,
            ItemRarity.Common or ItemRarity.Uncommon or ItemRarity.Rare or _ => 0,
        };
        ColorRgba color = look.Rarity == ItemRarity.Legendary ? s_legendaryCore : RarityPalette.Of(look.Rarity);
        float time = look.ReduceMotion ? 0f : look.Time;
        for (int i = 0; i < count; i++)
        {
            float phase = ((time * 0.55f) + (i / (float)count) + (seed % 13 * 0.077f)) % 1f;
            float x = ((i & 1) == 0 ? -1f : 1f) * (7f + (i * 1.6f));
            Vector2 at = foot + new Vector2(x, -3f - (phase * height));
            byte alpha = (byte)(240f * Math.Clamp((1f - phase) * 2f, 0f, 1f));
            int column = (int)MathF.Round(at.X / px);
            int row = (int)MathF.Round(at.Y / px);
            PixelGround.Block(batch, px, column, row, 1, 2, color.WithAlpha(alpha));
        }
    }

    // A common drop glints now and then, so it is found without shouting.
    private static void DrawSparkle(GeometryBatch batch, float px, Vector2 at, ulong seed, in LootLook look)
    {
        float phase = (look.Time + (seed % 25 * 0.1f)) % SparklePeriod;
        if (phase >= SparkleSeconds)
        {
            return;
        }

        float grow = MathF.Sin(phase / SparkleSeconds * MathF.PI);
        int arm = 1 + (int)MathF.Round(grow);
        ColorRgba white = ColorRgba.White.WithAlpha((byte)(look.ReduceFlashes ? 120 : 240));
        int column = (int)MathF.Round(at.X / px);
        int row = (int)MathF.Round(at.Y / px);
        PixelGround.Block(batch, px, column - arm, row, (arm * 2) + 1, 1, white);
        PixelGround.Block(batch, px, column, row - arm, 1, arm, white);
        PixelGround.Block(batch, px, column, row + 1, 1, arm, white);
    }

    // Four rays lying on the ground, turning an eighth at a time.
    private static void DrawStar(GeometryBatch batch, Vector2 centre, ColorRgba color, int turned)
    {
        float px = PixelGround.Pixel(batch);
        for (int ray = 0; ray < 4; ray++)
        {
            (float sin, float cos) = MathF.SinCos((ray * MathF.PI * 0.5f) + (turned * MathF.PI * 0.25f));
            for (float reach = RingRadius + 1.5f; reach < RingRadius + 9f; reach += px)
            {
                Vector2 at = centre + new Vector2(cos * reach, sin * reach * 0.6f);
                byte alpha = (byte)(235f - ((reach - RingRadius) * 16f));
                PixelGround.Block(batch, px, (int)MathF.Floor(at.X / px), (int)MathF.Floor(at.Y / px), 1, 1, color.WithAlpha(alpha));
            }
        }
    }
}
