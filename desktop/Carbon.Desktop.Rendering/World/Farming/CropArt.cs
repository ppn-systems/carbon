// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Farming;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>
/// The pictures of the six crops (ADR-103): seed mounds, a sprout of its own, a young plant, a grown one with flower or
/// unripe fruit and the ripe plant, each a table of blocks. Which of them a plot shows stands here and nowhere else.
/// </summary>
internal static class CropArt
{
    // Nothing of the seed mounds lies above this row, so they neither grow nor lean.
    private const int NoHinge = -100;

    private static readonly ColorRgba[] s_inks =
    [
        new(20, 24, 36, 255), // Outline
        new(47, 107, 79, 255), // LeafShade
        new(78, 154, 63, 255), // Leaf
        new(166, 210, 90, 255), // LeafLight
        new(184, 134, 46, 255), // StrawShade
        new(230, 184, 74, 255), // Straw
        new(246, 221, 140, 255), // StrawLight
        new(180, 83, 31, 255), // CarrotShade
        new(232, 130, 46, 255), // Carrot
        new(247, 180, 94, 255), // CarrotLight
        new(154, 107, 63, 255), // Stake
        new(185, 138, 85, 255), // Tuber
        new(221, 181, 124, 255), // TuberLight
        new(217, 200, 240, 255), // Blossom
        new(255, 243, 176, 255), // Pollen
        new(216, 67, 58, 255), // Tomato
        new(245, 144, 98, 255), // TomatoLight
        new(184, 90, 28, 255), // PumpkinShade
        new(224, 123, 40, 255), // Pumpkin
        new(247, 174, 74, 255), // PumpkinLight
        new(143, 163, 224, 255), // BudShade
        new(207, 224, 255, 255), // Petal
        new(242, 240, 224, 255), // White
    ];

    // Blocks of art pixels as (column, row, columns, rows, colour): column 0 is the plant's middle, row 0 the ground it
    // stands on and negative rows rise from there. The outline blocks of a picture are drawn before all the others.
    // One seed mound of 4x2 art pixels; a plot shows one at each of its three places.
    private static readonly CropPicture s_mounds = new(
        NoHinge,
        [
            new(-3, -3, 6, 4, CropInk.Outline),
            new(-2, -2, 4, 2, CropInk.Stake),
            new(-2, -2, 3, 1, CropInk.TuberLight),
        ]);

    private static readonly CropPicture s_wheatSprout = new(
        -3,
        [
            new(-1, -6, 3, 7, CropInk.Outline),
            new(-3, -4, 3, 4, CropInk.Outline),
            new(1, -5, 3, 5, CropInk.Outline),
            new(0, -5, 1, 5, CropInk.Leaf),
            new(-2, -3, 1, 2, CropInk.Leaf),
            new(-1, -1, 1, 1, CropInk.LeafShade),
            new(2, -4, 1, 3, CropInk.Leaf),
            new(1, -1, 1, 1, CropInk.LeafShade),
            new(0, -5, 1, 2, CropInk.LeafLight),
        ]);

    private static readonly CropPicture s_wheatYoung = new(
        -4,
        [
            new(-4, -8, 3, 9, CropInk.Outline),
            new(-1, -9, 3, 10, CropInk.Outline),
            new(2, -7, 3, 8, CropInk.Outline),
            new(-3, -7, 1, 7, CropInk.Leaf),
            new(0, -8, 1, 8, CropInk.Leaf),
            new(3, -6, 1, 6, CropInk.LeafShade),
            new(-3, -7, 1, 2, CropInk.LeafLight),
            new(0, -8, 1, 3, CropInk.LeafLight),
            new(1, -4, 1, 1, CropInk.Leaf),
            new(-4, -3, 1, 1, CropInk.LeafShade),
        ]);

    private static readonly CropPicture s_wheatGrown = new(
        -6,
        [
            new(-5, -10, 4, 6, CropInk.Outline),
            new(-2, -13, 4, 6, CropInk.Outline),
            new(1, -11, 4, 6, CropInk.Outline),
            new(-3, -6, 1, 6, CropInk.Leaf),
            new(0, -9, 1, 9, CropInk.Leaf),
            new(3, -7, 1, 7, CropInk.LeafShade),
            new(-4, -9, 2, 4, CropInk.Leaf),
            new(-1, -12, 2, 4, CropInk.Leaf),
            new(2, -10, 2, 4, CropInk.Leaf),
            new(-4, -9, 1, 2, CropInk.LeafLight),
            new(-1, -12, 1, 2, CropInk.LeafLight),
            new(2, -10, 1, 2, CropInk.LeafLight),
        ]);

    private static readonly CropPicture s_wheatRipe = new(
        -7,
        [
            new(-5, -10, 4, 6, CropInk.Outline),
            new(1, -12, 4, 7, CropInk.Outline),
            new(-1, -13, 5, 4, CropInk.Outline),
            new(-2, -10, 1, 10, CropInk.StrawShade),
            new(1, -11, 1, 11, CropInk.StrawShade),
            new(-4, -9, 2, 4, CropInk.Straw),
            new(-3, -10, 2, 1, CropInk.Straw),
            new(2, -10, 2, 4, CropInk.Straw),
            new(1, -12, 2, 2, CropInk.Straw),
            new(-4, -9, 1, 2, CropInk.StrawLight),
            new(2, -10, 1, 3, CropInk.StrawLight),
            new(1, -12, 2, 1, CropInk.StrawLight),
        ]);

    private static readonly CropPicture s_carrotSprout = new(
        -3,
        [
            new(-1, -4, 3, 5, CropInk.Outline),
            new(-3, -6, 3, 4, CropInk.Outline),
            new(1, -6, 3, 4, CropInk.Outline),
            new(0, -3, 1, 3, CropInk.Leaf),
            new(-1, -4, 1, 1, CropInk.Leaf),
            new(1, -4, 1, 1, CropInk.Leaf),
            new(-2, -5, 1, 2, CropInk.LeafLight),
            new(2, -5, 1, 2, CropInk.LeafLight),
        ]);

    private static readonly CropPicture s_carrotYoung = new(
        -4,
        [
            new(-2, -9, 4, 8, CropInk.Outline),
            new(-5, -7, 4, 5, CropInk.Outline),
            new(1, -8, 4, 5, CropInk.Outline),
            new(0, -7, 1, 7, CropInk.LeafShade),
            new(-1, -8, 2, 3, CropInk.LeafLight),
            new(-4, -6, 2, 3, CropInk.Leaf),
            new(2, -7, 2, 3, CropInk.Leaf),
            new(-2, -3, 2, 1, CropInk.Leaf),
            new(1, -4, 1, 1, CropInk.Leaf),
            new(-4, -6, 1, 1, CropInk.LeafLight),
        ]);

    private static readonly CropPicture s_carrotGrown = new(
        -5,
        [
            new(-3, -11, 6, 5, CropInk.Outline),
            new(-5, -9, 4, 5, CropInk.Outline),
            new(1, -10, 4, 5, CropInk.Outline),
            new(0, -9, 1, 9, CropInk.LeafShade),
            new(-2, -10, 4, 3, CropInk.Leaf),
            new(-4, -8, 2, 3, CropInk.Leaf),
            new(2, -9, 2, 3, CropInk.Leaf),
            new(-2, -4, 2, 1, CropInk.LeafShade),
            new(1, -5, 2, 1, CropInk.LeafShade),
            new(-1, -12, 3, 2, CropInk.White),
            new(-1, -10, 1, 1, CropInk.LeafLight),
            new(-4, -8, 1, 1, CropInk.LeafLight),
        ]);

    private static readonly CropPicture s_carrotRipe = new(
        -6,
        [
            new(-4, -4, 9, 5, CropInk.Outline),
            new(-2, -12, 5, 10, CropInk.Outline),
            new(-5, -10, 4, 5, CropInk.Outline),
            new(1, -11, 4, 5, CropInk.Outline),
            new(0, -9, 1, 6, CropInk.LeafShade),
            new(-1, -11, 2, 4, CropInk.LeafLight),
            new(-4, -9, 2, 3, CropInk.Leaf),
            new(2, -10, 2, 3, CropInk.Leaf),
            new(-3, -3, 7, 2, CropInk.Carrot),
            new(-2, -1, 5, 1, CropInk.CarrotShade),
            new(-2, -3, 3, 1, CropInk.CarrotLight),
        ]);

    private static readonly CropPicture s_potatoSprout = new(
        -2,
        [
            new(-3, -5, 5, 5, CropInk.Outline),
            new(0, -4, 4, 4, CropInk.Outline),
            new(-2, -7, 4, 4, CropInk.Outline),
            new(0, -1, 1, 1, CropInk.LeafShade),
            new(-2, -4, 3, 3, CropInk.Leaf),
            new(1, -3, 2, 2, CropInk.Leaf),
            new(-1, -6, 2, 2, CropInk.LeafLight),
        ]);

    private static readonly CropPicture s_potatoYoung = new(
        -3,
        [
            new(-4, -8, 8, 8, CropInk.Outline),
            new(-5, -6, 10, 5, CropInk.Outline),
            new(0, -2, 1, 2, CropInk.LeafShade),
            new(-3, -7, 6, 6, CropInk.Leaf),
            new(-4, -5, 8, 3, CropInk.Leaf),
            new(-3, -7, 3, 2, CropInk.LeafLight),
            new(1, -5, 2, 1, CropInk.LeafLight),
            new(1, -3, 3, 2, CropInk.LeafShade),
        ]);

    private static readonly CropPicture s_potatoGrown = new(
        -5,
        [
            new(-4, -11, 8, 11, CropInk.Outline),
            new(-5, -9, 10, 7, CropInk.Outline),
            new(0, -2, 1, 2, CropInk.LeafShade),
            new(-3, -10, 6, 9, CropInk.Leaf),
            new(-4, -8, 8, 5, CropInk.Leaf),
            new(-3, -10, 3, 2, CropInk.LeafLight),
            new(1, -5, 4, 2, CropInk.LeafShade),
            new(-3, -7, 2, 2, CropInk.Blossom),
            new(1, -9, 2, 2, CropInk.Blossom),
            new(2, -9, 1, 1, CropInk.Pollen),
        ]);

    private static readonly CropPicture s_potatoRipe = new(
        -6,
        [
            new(-3, -10, 7, 8, CropInk.Outline),
            new(-5, -8, 11, 4, CropInk.Outline),
            new(-5, -5, 6, 6, CropInk.Outline),
            new(0, -4, 6, 5, CropInk.Outline),
            new(-2, -9, 5, 6, CropInk.Leaf),
            new(-4, -7, 9, 2, CropInk.Leaf),
            new(-1, -11, 3, 2, CropInk.Blossom),
            new(0, -10, 1, 1, CropInk.Pollen),
            new(-4, -4, 4, 4, CropInk.Tuber),
            new(-4, -4, 2, 1, CropInk.TuberLight),
            new(1, -3, 4, 3, CropInk.Tuber),
            new(1, -3, 2, 1, CropInk.TuberLight),
        ]);

    private static readonly CropPicture s_tomatoSprout = new(
        -3,
        [
            new(-1, -6, 3, 7, CropInk.Outline),
            new(-3, -4, 4, 3, CropInk.Outline),
            new(0, -6, 4, 3, CropInk.Outline),
            new(0, -5, 1, 5, CropInk.Leaf),
            new(-2, -3, 2, 1, CropInk.LeafLight),
            new(1, -5, 2, 1, CropInk.LeafLight),
        ]);

    private static readonly CropPicture s_tomatoYoung = new(
        -5,
        [
            new(-1, -10, 3, 11, CropInk.Outline),
            new(-4, -8, 5, 5, CropInk.Outline),
            new(0, -6, 5, 5, CropInk.Outline),
            new(0, -9, 1, 9, CropInk.Stake),
            new(-3, -7, 3, 3, CropInk.Leaf),
            new(1, -5, 3, 3, CropInk.Leaf),
            new(-3, -7, 2, 1, CropInk.LeafLight),
            new(1, -5, 2, 1, CropInk.LeafLight),
            new(-2, -3, 2, 1, CropInk.LeafShade),
        ]);

    private static readonly CropPicture s_tomatoGrown = new(
        -6,
        [
            new(-1, -13, 3, 14, CropInk.Outline),
            new(-4, -11, 5, 9, CropInk.Outline),
            new(0, -9, 5, 8, CropInk.Outline),
            new(0, -12, 1, 12, CropInk.Stake),
            new(-3, -10, 3, 7, CropInk.Leaf),
            new(1, -8, 3, 6, CropInk.Leaf),
            new(-3, -10, 2, 2, CropInk.LeafLight),
            new(1, -8, 2, 1, CropInk.LeafLight),
            new(2, -5, 2, 2, CropInk.Straw),
            new(-2, -8, 2, 2, CropInk.Pollen),
        ]);

    private static readonly CropPicture s_tomatoRipe = new(
        -7,
        [
            new(-1, -13, 3, 14, CropInk.Outline),
            new(-2, -9, 5, 7, CropInk.Outline),
            new(-5, -9, 5, 5, CropInk.Outline),
            new(0, -12, 5, 5, CropInk.Outline),
            new(0, -6, 5, 5, CropInk.Outline),
            new(0, -12, 1, 12, CropInk.Stake),
            new(-1, -8, 3, 5, CropInk.Leaf),
            new(-4, -8, 3, 3, CropInk.Tomato),
            new(1, -11, 3, 3, CropInk.Tomato),
            new(1, -5, 3, 3, CropInk.Tomato),
            new(-4, -8, 2, 1, CropInk.TomatoLight),
            new(1, -11, 2, 1, CropInk.TomatoLight),
            new(1, -5, 2, 1, CropInk.TomatoLight),
        ]);

    private static readonly CropPicture s_pumpkinSprout = new(
        -2,
        [
            new(-5, -5, 5, 5, CropInk.Outline),
            new(0, -5, 5, 5, CropInk.Outline),
            new(0, -2, 1, 2, CropInk.LeafShade),
            new(-4, -4, 3, 3, CropInk.Leaf),
            new(1, -4, 3, 3, CropInk.Leaf),
            new(-1, -2, 1, 1, CropInk.LeafShade),
            new(1, -2, 1, 1, CropInk.LeafShade),
            new(-4, -4, 2, 1, CropInk.LeafLight),
            new(1, -4, 2, 1, CropInk.LeafLight),
        ]);

    private static readonly CropPicture s_pumpkinYoung = new(
        -3,
        [
            new(-5, -7, 6, 5, CropInk.Outline),
            new(-1, -8, 6, 5, CropInk.Outline),
            new(-2, -3, 1, 3, CropInk.LeafShade),
            new(1, -4, 1, 4, CropInk.LeafShade),
            new(-4, -6, 4, 3, CropInk.Leaf),
            new(0, -7, 4, 3, CropInk.Leaf),
            new(-4, -6, 2, 1, CropInk.LeafLight),
            new(0, -7, 2, 1, CropInk.LeafLight),
            new(-1, -2, 2, 2, CropInk.Leaf),
        ]);

    private static readonly CropPicture s_pumpkinGrown = new(
        -5,
        [
            new(-5, -10, 6, 6, CropInk.Outline),
            new(-1, -11, 6, 6, CropInk.Outline),
            new(-4, -6, 8, 7, CropInk.Outline),
            new(-3, -5, 1, 4, CropInk.LeafShade),
            new(2, -6, 1, 5, CropInk.LeafShade),
            new(-4, -9, 4, 4, CropInk.Leaf),
            new(0, -10, 4, 4, CropInk.Leaf),
            new(-3, -5, 6, 5, CropInk.Leaf),
            new(-2, -5, 1, 5, CropInk.LeafShade),
            new(-4, -9, 3, 1, CropInk.LeafLight),
            new(0, -10, 3, 1, CropInk.LeafLight),
            new(-1, -8, 2, 2, CropInk.Straw),
        ]);

    private static readonly CropPicture s_pumpkinRipe = new(
        -7,
        [
            new(-5, -7, 11, 7, CropInk.Outline),
            new(-4, -8, 9, 9, CropInk.Outline),
            new(-1, -11, 4, 5, CropInk.Outline),
            new(0, -10, 2, 3, CropInk.LeafShade),
            new(2, -10, 2, 2, CropInk.Leaf),
            new(-4, -6, 9, 5, CropInk.Pumpkin),
            new(-3, -7, 7, 7, CropInk.Pumpkin),
            new(-2, -7, 1, 7, CropInk.PumpkinShade),
            new(2, -7, 1, 7, CropInk.PumpkinShade),
            new(-4, -5, 2, 2, CropInk.PumpkinLight),
            new(-1, -7, 2, 3, CropInk.PumpkinLight),
        ]);

    private static readonly CropPicture s_moonflowerSprout = new(
        -3,
        [
            new(-1, -6, 3, 7, CropInk.Outline),
            new(0, -6, 4, 3, CropInk.Outline),
            new(0, -5, 1, 5, CropInk.Leaf),
            new(1, -5, 2, 1, CropInk.Leaf),
            new(2, -4, 1, 1, CropInk.BudShade),
        ]);

    private static readonly CropPicture s_moonflowerYoung = new(
        -5,
        [
            new(-1, -10, 3, 11, CropInk.Outline),
            new(-4, -6, 5, 3, CropInk.Outline),
            new(0, -8, 5, 3, CropInk.Outline),
            new(0, -9, 1, 9, CropInk.Leaf),
            new(-3, -5, 3, 1, CropInk.LeafLight),
            new(1, -7, 3, 1, CropInk.LeafLight),
            new(-1, -9, 3, 1, CropInk.Leaf),
        ]);

    private static readonly CropPicture s_moonflowerGrown = new(
        -7,
        [
            new(-2, -12, 5, 6, CropInk.Outline),
            new(-1, -8, 3, 9, CropInk.Outline),
            new(-4, -5, 5, 3, CropInk.Outline),
            new(0, -6, 5, 3, CropInk.Outline),
            new(0, -7, 1, 7, CropInk.Leaf),
            new(-3, -4, 3, 1, CropInk.Leaf),
            new(1, -5, 3, 1, CropInk.Leaf),
            new(-1, -11, 3, 4, CropInk.BudShade),
            new(0, -12, 1, 2, CropInk.Petal),
            new(-1, -8, 3, 1, CropInk.LeafLight),
        ]);

    private static readonly CropPicture s_moonflowerRipe = new(
        -6,
        [
            new(-4, -11, 9, 5, CropInk.Outline),
            new(-2, -13, 5, 9, CropInk.Outline),
            new(-4, -5, 5, 3, CropInk.Outline),
            new(0, -6, 5, 3, CropInk.Outline),
            new(0, -5, 1, 5, CropInk.Leaf),
            new(-3, -4, 3, 1, CropInk.Leaf),
            new(1, -5, 3, 1, CropInk.Leaf),
            new(-3, -10, 7, 3, CropInk.Petal),
            new(-1, -12, 3, 7, CropInk.Petal),
            new(-2, -11, 5, 5, CropInk.Petal),
            new(-1, -10, 3, 3, CropInk.Pollen),
        ]);

    /// <summary>Gets the colour of an ink.</summary>
    public static ColorRgba ColourOf(CropInk ink) => s_inks[(int)ink];

    /// <summary>
    /// Gets what a crop shows at a stage: seed mounds for the first half of stage 0, its sprout after, and from stage 1
    /// on the plant of the stage, one art pixel taller in the second half of a growing one.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">No picture exists for <paramref name="crop"/>.</exception>
    public static CropLook LookOf(CropKind crop, int stage, float stageShare)
    {
        bool secondHalf = stageShare >= 0.5f;
        if (stage <= 0 && !secondHalf)
        {
            return new CropLook(s_mounds, Taller: false);
        }

        return new CropLook(PictureOf(crop, stage), Taller: secondHalf && stage > 0 && stage < FarmingRules.RipeStage);
    }

    // Stage 0 here is the sprout; the mounds before it are the same for every crop.
    private static CropPicture PictureOf(CropKind crop, int stage) => crop switch
    {
        CropKind.Wheat => stage switch
        {
            0 => s_wheatSprout,
            1 => s_wheatYoung,
            2 => s_wheatGrown,
            _ => s_wheatRipe,
        },
        CropKind.Carrot => stage switch
        {
            0 => s_carrotSprout,
            1 => s_carrotYoung,
            2 => s_carrotGrown,
            _ => s_carrotRipe,
        },
        CropKind.Potato => stage switch
        {
            0 => s_potatoSprout,
            1 => s_potatoYoung,
            2 => s_potatoGrown,
            _ => s_potatoRipe,
        },
        CropKind.Tomato => stage switch
        {
            0 => s_tomatoSprout,
            1 => s_tomatoYoung,
            2 => s_tomatoGrown,
            _ => s_tomatoRipe,
        },
        CropKind.Pumpkin => stage switch
        {
            0 => s_pumpkinSprout,
            1 => s_pumpkinYoung,
            2 => s_pumpkinGrown,
            _ => s_pumpkinRipe,
        },
        CropKind.Moonflower => stage switch
        {
            0 => s_moonflowerSprout,
            1 => s_moonflowerYoung,
            2 => s_moonflowerGrown,
            _ => s_moonflowerRipe,
        },
        CropKind.None or _ => throw new ArgumentOutOfRangeException(nameof(crop), crop, "No picture for this crop."),
    };
}
