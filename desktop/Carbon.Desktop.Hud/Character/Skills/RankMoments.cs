// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>
/// The moment a rank is gained while a skill window is open: the new pip swells and a ring of cells opens around the
/// icon. Never on the first look.
/// </summary>
internal sealed class RankMoments
{
    internal const float SwellSeconds = 0.22f;
    internal const float RingSeconds = 0.5f;
    private const float Swell = 0.6f;
    private const float FlashShare = 0.35f;
    private const int RingCells = 16;

    private readonly Dictionary<ushort, (byte Rank, float At)> _seen = new(16);

    public void Forget() => _seen.Clear();

    public void Observe(IWorldReadModel world, IReadOnlyList<SkillDefinition> skills, float time)
    {
        for (int i = 0; i < skills.Count; i++)
        {
            ushort id = skills[i].Id;
            byte rank = world.Growth.GetSkillRank(id);
            if (!_seen.TryGetValue(id, out (byte Rank, float At) seen))
            {
                _seen[id] = (rank, float.NegativeInfinity);
            }
            else if (rank != seen.Rank)
            {
                _seen[id] = (rank, rank > seen.Rank ? time : float.NegativeInfinity);
            }
        }
    }

    /// <summary>Gets the size of the newest pip of <paramref name="skillId"/> as a multiple of the others.</summary>
    public float PipSwell(ushort skillId, float time, bool reduceMotion)
    {
        float since = this.Since(skillId, time);
        return reduceMotion || since >= SwellSeconds ? 1f : 1f + (Swell * (1f - (since / SwellSeconds)));
    }

    /// <summary>Gets how strong the ring still is, 0 once it is over.</summary>
    public float RingStrength(ushort skillId, float time, bool reduceFlashes)
    {
        float since = this.Since(skillId, time);
        return since >= RingSeconds ? 0f : (1f - (since / RingSeconds)) * (reduceFlashes ? FlashShare : 1f);
    }

    public void DrawRing(GeometryBatch batch, ushort skillId, Vector2 center, float radius, float time, bool reduceMotion, bool reduceFlashes)
    {
        float strength = this.RingStrength(skillId, time, reduceFlashes);
        if (strength <= 0f)
        {
            return;
        }

        float open = reduceMotion ? 1f : UiMotion.EaseOutCubic(Math.Clamp(this.Since(skillId, time) / RingSeconds, 0f, 1f));
        float reach = radius * (0.7f + (0.45f * open));
        float cell = MathF.Max(3f, MathF.Round(radius * 0.12f));
        ColorRgba color = UiPalette.TextWarm with { A = (byte)(255f * strength) };
        for (int i = 0; i < RingCells; i++)
        {
            (float sin, float cos) = MathF.SinCos(i * MathF.Tau / RingCells);
            batch.FillRectangle(new RectangleF(MathF.Round(center.X + (cos * reach) - (cell * 0.5f)), MathF.Round(center.Y + (sin * reach) - (cell * 0.5f)), cell, cell), color);
        }
    }

    private float Since(ushort skillId, float time) =>
        _seen.TryGetValue(skillId, out (byte Rank, float At) seen) ? MathF.Max(0f, time - seen.At) : float.PositiveInfinity;
}
