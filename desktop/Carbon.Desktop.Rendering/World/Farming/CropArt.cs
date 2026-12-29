// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Farming;
using Carbon.Maps.Farming;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>Which picture of <see cref="CropDrawings"/> a plot shows stands here and nowhere else.</summary>
internal static class CropArt
{
    private const int Stages = FarmingRules.RipeStage + 1;

    // By crop (CropKind without None): the mound, then the sprout of stage 0 and the plants of the stages after it.
    private static readonly CropPicture[] s_mounds = Compile(
        CropDrawings.WheatMound, CropDrawings.CarrotMound, CropDrawings.PotatoMound,
        CropDrawings.TomatoMound, CropDrawings.PumpkinMound, CropDrawings.MoonflowerMound);

    private static readonly CropSketch[] s_sketches =
    [
        CropDrawings.WheatSprout, CropDrawings.WheatYoung, CropDrawings.WheatGrown, CropDrawings.WheatRipe,
        CropDrawings.CarrotSprout, CropDrawings.CarrotYoung, CropDrawings.CarrotGrown, CropDrawings.CarrotRipe,
        CropDrawings.PotatoSprout, CropDrawings.PotatoYoung, CropDrawings.PotatoGrown, CropDrawings.PotatoRipe,
        CropDrawings.TomatoSprout, CropDrawings.TomatoYoung, CropDrawings.TomatoGrown, CropDrawings.TomatoRipe,
        CropDrawings.PumpkinSprout, CropDrawings.PumpkinYoung, CropDrawings.PumpkinGrown, CropDrawings.PumpkinRipe,
        CropDrawings.MoonflowerSprout, CropDrawings.MoonflowerYoung, CropDrawings.MoonflowerGrown, CropDrawings.MoonflowerRipe,
    ];

    private static readonly CropPicture[] s_plants = Compile(s_sketches);

    // The same plants in the second half of a stage, each drawn anew round its longer stem.
    private static readonly CropPicture[] s_taller = Compile(Array.ConvertAll(s_sketches, sketch => sketch.Grown()));

    /// <summary>
    /// Gets what a crop shows at a stage: its seed mound for the first half of stage 0, its sprout after, and from stage 1
    /// on the plant of the stage, taller in the second half of a growing one.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">No picture exists for <paramref name="crop"/>.</exception>
    public static CropLook LookOf(CropKind crop, int stage, float stageShare)
    {
        int index = IndexOf(crop);
        bool secondHalf = stageShare >= 0.5f;
        if (stage <= 0 && !secondHalf)
        {
            return new CropLook(s_mounds[index], Taller: false);
        }

        int grown = Math.Clamp(stage, 0, FarmingRules.RipeStage);
        bool taller = secondHalf && grown > 0 && grown < FarmingRules.RipeStage;
        return new CropLook((taller ? s_taller : s_plants)[(index * Stages) + grown], taller);
    }

    private static int IndexOf(CropKind crop) => crop switch
    {
        CropKind.Wheat => 0,
        CropKind.Carrot => 1,
        CropKind.Potato => 2,
        CropKind.Tomato => 3,
        CropKind.Pumpkin => 4,
        CropKind.Moonflower => 5,
        CropKind.None or _ => throw new ArgumentOutOfRangeException(nameof(crop), crop, "No picture for this crop."),
    };

    private static CropPicture[] Compile(params ReadOnlySpan<CropSketch> sketches)
    {
        CropPicture[] pictures = new CropPicture[sketches.Length];
        for (int i = 0; i < pictures.Length; i++)
        {
            pictures[i] = CropCompiler.Compile(sketches[i]);
        }

        return pictures;
    }
}
