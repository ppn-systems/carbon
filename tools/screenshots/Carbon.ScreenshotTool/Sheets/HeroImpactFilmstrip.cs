// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// Impact filmstrip (<c>hero_impact.bmp</c> from <c>--showcase</c>): pairs of rows for the same swing at a slime, a whiff
/// and a confirmed hit that arrived during the wind-up (as on LAN), sampled at equal real-time steps. The hit row runs
/// through the real <see cref="ImpactPresenter"/>: the target flashes only when the blade reaches it, and the hero's pose
/// holds (hit-stop) and then catches up so both rows end on the same frame (docs/art/combat-animation.md §3.4).
/// </summary>
internal sealed class HeroImpactFilmstrip : IShowcaseSheet
{
    private const float Zoom = 2f;
    private const float ArtPixel = 1.5f;
    private const float LabelWidth = 150f;
    private const float ColWidth = 125f;
    private const float FirstRowY = 60f;
    private const float RowHeight = 108f;
    private const int Columns = 9;
    private const float FrameDt = 1f / 120f;

    // Under Reduce Motion the slime only flashes.
    private const string StillRow = "Sword, hit\nReduce Motion";

    // Wild Slime's monster rig id (catalog.cvg.json).
    private const ushort SlimeRigId = 101;

    // (label, action kind, held item id, hit, critical): item ids are the shipped catalogue (items.json): 3 Iron Sword,
    // 1 Wood Axe, 0 bare hands.
    private static readonly (string Label, ActionAnimationKind Kind, uint ItemId, bool Hit, bool Crit)[] s_rows =
    [
        ("Sword, whiff", ActionAnimationKind.SwordSlash, 3U, false, false),
        ("Sword, hit", ActionAnimationKind.SwordSlash, 3U, true, false),
        ("Axe, whiff", ActionAnimationKind.AxeChop, 1U, false, false),
        ("Axe, crit", ActionAnimationKind.AxeChop, 1U, true, true),
        ("Fists, hit", ActionAnimationKind.Punch, 0U, true, false),
        (StillRow, ActionAnimationKind.SwordSlash, 3U, true, false),
    ];

    public void Draw(SheetSurface surface)
    {
        GeometryBatch geom = surface.Geometry;
        SpriteBatch sprites = surface.Sprites;
        VectorArtLibrary art = surface.Art;
        if (art.DefaultCharacterRig is not { } hero || !art.TryGetMonster(SlimeRigId, out CompiledVectorRig? slime))
        {
            return;
        }

        surface.Clear(SheetColours.Page);
        Span<float> shownAt = stackalloc float[Columns];
        Span<float> flashAt = stackalloc float[Columns];
        Span<bool> frozenAt = stackalloc bool[Columns];
        Span<float> recoilAt = stackalloc float[Columns];

        // One art pixel of the world at 900p, so the page shows the effects players see (Low draws with no minimum).
        geom.MinLineThickness = ArtPixel;
        geom.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * surface.Screen);
        for (int row = 0; row < s_rows.Length; row++)
        {
            (string name, ActionAnimationKind kind, uint itemId, bool hit, bool crit) = s_rows[row];
            Simulate(kind, hit, crit, shownAt, flashAt, frozenAt, recoilAt);
            CompiledItemVectorArt? item = null;
            if (itemId != 0U)
            {
                _ = art.TryGetItem(itemId, out item);
            }

            HeroAttackTiming timing = HeroAttackTiming.For(HeroAttackTiming.StyleOf(kind, 0));
            for (int col = 0; col < Columns; col++)
            {
                float cellX = LabelWidth + (col * ColWidth);
                float cellY = FirstRowY + (row * RowHeight);
                geom.FillRectangle(new RectangleF((cellX + 3f) / Zoom, (cellY + 3f) / Zoom, (ColWidth - 6f) / Zoom, (RowHeight - 6f) / Zoom),
                    SheetColours.Cell);

                Vector2 heroFoot = new((cellX + (ColWidth * 0.30f)) / Zoom, (cellY + (RowHeight * 0.82f)) / Zoom);
                Vector2 slimeFoot = heroFoot + new Vector2(21f, 0f);
                ActionState shown = new(kind, timing.Total, timing.Total * (1f - MathF.Min(shownAt[col], 0.9999f)), Vector2.UnitX, itemId, 0);
                geom.FillCircle(slimeFoot + new Vector2(1f, 1f), 8f, new ColorRgba(0, 0, 0, 80), 12);

                // The slime gives way as it does in the world: pushed away from the blade and squashed.
                (float push, Vector2 squash) = recoilAt[col] > 0f && name != StillRow
                    ? MonsterHurtPose.Sample(HurtWindow.Seconds - recoilAt[col], 1f)
                    : (0f, Vector2.One);
                VectorRigRenderer.DrawEntityRig(
                    geom, slime, slimeFoot + new Vector2(push, 0f), Direction8.West, "idle", 0.3f, isNormalized: false,
                    hitFlash: flashAt[col] * 0.9f, extraStretch: squash);
                VectorRigRenderer.DrawEntityRig(
                    geom,
                    hero,
                    heroFoot + ActorClipResolver.AttackLean(in shown),
                    Direction8.East,
                    ActorClipResolver.ResolveCharacterClip(hero, shown, 0f, moving: false),
                    shown.Progress,
                    isNormalized: true,
                    equippedItem: item,
                    action: shown);
                WeaponTrailRenderer.Draw(geom, hero, item, heroFoot, Direction8.East, in shown, 0);
                if (frozenAt[col])
                {
                    geom.DrawRectangle(new RectangleF((cellX + 3f) / Zoom, (cellY + 3f) / Zoom, (ColWidth - 6f) / Zoom, (RowHeight - 6f) / Zoom),
                        new ColorRgba(251, 113, 133, 255), 0.8f);
                }
            }
        }

        geom.End();
        geom.MinLineThickness = 0f;

        sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        surface.Label("HERO IMPACT: HIT CONFIRMED DURING WIND-UP, PRESENTED AT CONTACT (RED = HIT-STOP)", new Vector2(16f, 14f), SheetColours.Gold,
            1.0f);
        for (int row = 0; row < s_rows.Length; row++)
        {
            (string label, ActionAnimationKind kind, _, bool hit, bool crit) = s_rows[row];
            Simulate(kind, hit, crit, shownAt, flashAt, frozenAt, recoilAt);
            HeroAttackTiming timing = HeroAttackTiming.For(HeroAttackTiming.StyleOf(kind, 0));
            float y = FirstRowY + (row * RowHeight) + 30f;
            surface.Label(label, new Vector2(12f, y), SheetColours.White, 0.9f);
            for (int col = 0; col < Columns; col++)
            {
                float ms = col * timing.Total / (Columns - 1) * 1000f;
                string text = string.Create(CultureInfo.InvariantCulture, $"{ms:0}ms clip {shownAt[col]:0.00}");
                Vector2 at = new(LabelWidth + (col * ColWidth) + 8f, FirstRowY + (row * RowHeight) + 6f);
                surface.Label(text, at, frozenAt[col] ? new ColorRgba(251, 113, 133, 255) : SheetColours.Cyan, 0.62f);
            }
        }

        sprites.End();
        surface.Save("hero_impact.bmp");
    }

    // Steps the real presenter at 120 Hz through one swing and records, at each column's real time, the displayed clip
    // time, the slime's flash and whether the hit-stop holds the pose.
    private static void Simulate(ActionAnimationKind kind, bool hit, bool crit, Span<float> shownAt, Span<float> flashAt, Span<bool> frozenAt,
        Span<float> recoilAt)
    {
        HeroAttackTiming timing = HeroAttackTiming.For(HeroAttackTiming.StyleOf(kind, 0));
        ImpactPresenter presenter = new();
        StrikeImpactEvent[] hits = hit ? [new StrikeImpactEvent(1UL, 2UL, Vector2.Zero, crit ? 40f : 12f, 50f, crit, false, true, false)] : [];
        int col = 0;
        int steps = (int)MathF.Ceiling(timing.Total / FrameDt);
        for (int frame = 0; frame <= steps && col < Columns; frame++)
        {
            float t = frame * FrameDt;
            ActionState session = new(kind, timing.Total, MathF.Max(1e-4f, timing.Total - t), Vector2.UnitX, 0U, 0);
            presenter.Step(session, Vector2.UnitX, frame == 1 ? hits : [], FrameDt, ImpactFeelOptions.Default);
            float columnTime = col * timing.Total / (Columns - 1);
            if (t + (FrameDt * 0.5f) >= columnTime)
            {
                shownAt[col] = ActorClipResolver.ShownAction(session, presenter).Progress;
                flashAt[col] = presenter.FlashFor(2UL);
                frozenAt[col] = presenter.IsFrozen;
                recoilAt[col] = presenter.RecoilFor(2UL);
                col++;
            }
        }

        for (; col < Columns; col++)
        {
            shownAt[col] = 1f;
            flashAt[col] = 0f;
            frozenAt[col] = false;
            recoilAt[col] = 0f;
        }
    }
}
