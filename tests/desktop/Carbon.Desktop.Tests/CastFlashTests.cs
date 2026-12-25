// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Skills;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A skill cast flashes at the hand: nothing of it is painted on the body of the caster.</summary>
public sealed class CastFlashTests
{
    private const float ArtPixel = 1.5f;

    private static readonly Vector2 s_caster = new(300f, 300f);

    [Fact]
    public void No_flash_of_a_cast_touches_the_chest()
    {
        PixelQuad[] quads = new PixelQuad[PixelSurface.MaxQuads];
        for (int way = 0; way < 16; way++)
        {
            (float sin, float cos) = MathF.SinCos(way * MathF.Tau / 16f);
            PixelSurface surface = new(quads, ArtPixel);
            CastFlashPainter.Paint(ref surface, CastFlash.Hand(s_caster, new Vector2(cos, sin)), UiAccent, reduceFlashes: false);

            surface.Quads.Should().BeLessThanOrEqualTo(15, "a flash is at most 60 vertices");
            ClearOfChest(quads, surface.Quads);
        }
    }

    [Fact]
    public void The_motes_that_close_on_the_hand_stay_off_the_chest()
    {
        PixelQuad[] quads = new PixelQuad[PixelSurface.MaxQuads];
        for (int way = 0; way < 16; way++)
        {
            (float sin, float cos) = MathF.SinCos(way * MathF.Tau / 16f);
            foreach (float progress in (float[])[0f, 0.1f])
            {
                PixelSurface surface = new(quads, ArtPixel);
                CastFrame frame = CastFrame.At(s_caster, new Vector2(cos, sin), ActionAnimationKind.ArcaneWave, progress, reduceMotion: false);
                CastMotesPainter.Paint(ref surface, in frame, UiAccent);

                ClearOfChest(quads, surface.Quads);
            }
        }
    }

    [Fact]
    public void The_flash_is_short_and_its_light_dies_away()
    {
        new CastFlash(CastMotesPainter.Seconds - 0.01f).IsShown.Should().BeFalse();
        new CastFlash(CastMotesPainter.Seconds).IsShown.Should().BeTrue();
        new CastFlash(CastMotesPainter.Seconds + CastFlash.Seconds).IsShown.Should().BeFalse();
        new CastFlash(CastMotesPainter.Seconds).Light.Should().Be(CastFlash.LightIntensity);
        new CastFlash(CastMotesPainter.Seconds + CastFlash.LightSeconds).Light.Should().Be(0f);
    }

    [Fact]
    public void No_sheet_of_a_skill_that_lands_on_its_caster_is_drawn()
    {
        List<WorldVfxEvent> effects = [];
        foreach (SkillDefinition skill in SkillCatalog.Skills.All)
        {
            if (skill.EffectKind == SkillEffectKind.GroundNova)
            {
                continue;
            }

            for (byte level = 1; level <= skill.MaxRank; level++)
            {
                SkillSpec spec = skill.EvaluateRank(level);
                SkillVfx.Emit(effects, s_caster, s_caster + new Vector2(50f, 0f), Vector2.UnitX, skill, in spec, followEntityId: 0UL, followLocal: true);
            }
        }

        effects.Should().NotBeEmpty("the sheets are still heard");
        effects.Should().OnlyContain(e => e.Unseen);
    }

    private static ColorRgba UiAccent => new(192, 132, 252);

    private static void ClearOfChest(PixelQuad[] quads, int count)
    {
        for (int i = 0; i < count; i++)
        {
            PixelQuad quad = quads[i];
            float left = (quad.X * ArtPixel) - s_caster.X;
            float top = (quad.Y * ArtPixel) - s_caster.Y;
            bool off = left >= 6f || left + (quad.Width * ArtPixel) <= -6f || top >= -4f || top + (quad.Height * ArtPixel) <= -16f;
            off.Should().BeTrue("({0}, {1}) is on the chest", left, top);
        }
    }
}
