// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Compiled.Rigs;

namespace Carbon.Desktop.VectorArt.Characters.Armor;

/// <summary>
/// The head pieces, in design units on the Headgear bone.
/// </summary>
internal static class HeadArmorModels
{
    /// <summary>Gets the design height above which the piece covers the hair, or negative infinity for an open one.</summary>
    internal static float HairLine(ArmourStyle style) => style switch
    {
        ArmourStyle.Cap => -29.4f,
        ArmourStyle.Hood => -29.0f,
        ArmourStyle.Horned => -29.4f,
        ArmourStyle.Chitin => -29.0f,
        ArmourStyle.Crown or ArmourStyle.Circlet => float.NegativeInfinity,
        ArmourStyle.None or ArmourStyle.Greathelm or ArmourStyle.Tunic or ArmourStyle.Jerkin or ArmourStyle.Cuirass or ArmourStyle.Scale or
            ArmourStyle.Robe or ArmourStyle.Wrap or ArmourStyle.Greaves or ArmourStyle.Plate or ArmourStyle.Skirt or ArmourStyle.Apron or ArmourStyle.Shoe or
            ArmourStyle.TallBoot or ArmourStyle.Sabaton or _ => -29.0f,
    };

    private static readonly RigPart[] s_capFront =
    [
        new(PartTone.Main, true, true, (-7.8f, -29.0f), (-7.2f, -32.8f), (-3.4f, -36.0f), (3.4f, -36.0f), (7.2f, -32.8f), (7.8f, -29.0f)),
        new(PartTone.Second, false, false, (-7.6f, -31.4f), (7.6f, -31.4f), (7.6f, -29.8f), (-7.6f, -29.8f)),
        new(PartTone.Main, true, false, (-9.2f, -30.0f), (9.2f, -30.0f), (7.8f, -28.0f), (-7.8f, -28.0f)),
        new(PartTone.Trim, true, false, (3.6f, -33.0f), (9.6f, -39.8f), (9.0f, -34.6f), (6.0f, -31.4f)),
    ];

    private static readonly RigPart[] s_capSide =
    [
        new(PartTone.Main, true, true, (-7.8f, -29.0f), (-7.0f, -33.2f), (-2.8f, -36.2f), (3.0f, -35.6f), (7.0f, -31.8f), (7.4f, -29.0f)),
        new(PartTone.Second, false, false, (-7.4f, -31.2f), (7.2f, -31.2f), (7.2f, -29.6f), (-7.4f, -29.6f)),
        new(PartTone.Main, true, false, (4.6f, -30.6f), (11.4f, -29.2f), (10.8f, -27.8f), (4.6f, -28.2f)),
        new(PartTone.Trim, true, false, (-3.6f, -33.2f), (-10.4f, -39.0f), (-9.6f, -34.2f), (-5.6f, -31.6f)),
    ];

    private static readonly RigPart[] s_capBack =
    [
        new(PartTone.Main, true, true, (-7.8f, -29.0f), (-7.2f, -32.8f), (-3.4f, -36.0f), (3.4f, -36.0f), (7.2f, -32.8f), (7.8f, -29.0f)),
        new(PartTone.Second, false, false, (-7.6f, -31.4f), (7.6f, -31.4f), (7.6f, -29.8f), (-7.6f, -29.8f)),
        new(PartTone.Main, true, false, (-9.2f, -30.0f), (9.2f, -30.0f), (7.8f, -28.0f), (-7.8f, -28.0f)),
        new(PartTone.Trim, true, false, (-6.0f, -31.4f), (-9.0f, -34.6f), (-9.6f, -39.8f), (-3.6f, -33.0f)),
    ];

    private static readonly RigPart[] s_hoodFront =
    [
        new(PartTone.Main, true, true, (-9.0f, -28.6f), (-7.4f, -33.8f), (-2.4f, -36.6f), (2.4f, -36.6f), (7.4f, -33.8f), (9.0f, -28.6f)),
        new(PartTone.Main, true, true, (-9.0f, -29.0f), (-5.6f, -29.6f), (-5.4f, -23.0f), (-6.4f, -20.0f), (-9.6f, -22.0f)),
        new(PartTone.Main, true, true, (9.6f, -22.0f), (6.4f, -20.0f), (5.4f, -23.0f), (5.6f, -29.6f), (9.0f, -29.0f)),
        new(PartTone.Main, true, false, (-2.6f, -36.2f), (0.0f, -39.4f), (2.6f, -36.2f)),
        new(PartTone.Trim, false, false, (-6.0f, -30.0f), (6.0f, -30.0f), (6.0f, -28.6f), (-6.0f, -28.6f)),
    ];

    private static readonly RigPart[] s_hoodSide =
    [
        new(PartTone.Main, true, true, (-9.4f, -27.0f), (-8.4f, -33.4f), (-3.0f, -36.8f), (3.4f, -35.8f), (7.8f, -31.6f), (8.2f, -28.6f)),
        new(PartTone.Main, true, true, (-9.4f, -28.0f), (-3.0f, -29.4f), (-2.2f, -22.0f), (-4.6f, -19.8f), (-9.6f, -22.0f)),
        new(PartTone.Main, true, false, (-8.2f, -33.0f), (-13.0f, -28.6f), (-8.8f, -25.4f)),
        new(PartTone.Trim, false, false, (-2.6f, -29.8f), (7.8f, -30.0f), (8.2f, -28.6f), (-2.6f, -28.4f)),
    ];

    private static readonly RigPart[] s_hoodBack =
    [
        new(PartTone.Main, true, true, (-9.0f, -28.6f), (-7.4f, -33.8f), (-2.4f, -36.6f), (2.4f, -36.6f), (7.4f, -33.8f), (9.0f, -28.6f)),
        new(PartTone.Main, true, true, (-9.0f, -28.8f), (9.0f, -28.8f), (8.0f, -22.0f), (3.0f, -19.0f), (-3.0f, -19.0f), (-8.0f, -22.0f)),
        new(PartTone.Main, true, false, (-2.6f, -36.2f), (0.0f, -39.4f), (2.6f, -36.2f)),
        new(PartTone.Second, false, false, (-0.7f, -35.6f), (0.7f, -35.6f), (0.7f, -20.0f), (-0.7f, -20.0f)),
    ];

    private static readonly RigPart[] s_greathelmFront =
    [
        new(PartTone.Main, true, true, (-7.8f, -32.0f), (-4.8f, -35.8f), (4.8f, -35.8f), (7.8f, -32.0f), (7.8f, -21.4f), (-7.8f, -21.4f)),
        new(PartTone.Trim, true, false, (-2.2f, -35.6f), (2.2f, -35.6f), (1.4f, -40.0f), (-2.8f, -38.6f)),
        new(PartTone.Dark, false, false, (-6.4f, -28.0f), (6.4f, -28.0f), (6.4f, -25.0f), (-6.4f, -25.0f)),
        new(PartTone.Glow, false, false, (-4.6f, -27.2f), (-1.6f, -27.2f), (-1.6f, -25.8f), (-4.6f, -25.8f)),
        new(PartTone.Glow, false, false, (1.6f, -27.2f), (4.6f, -27.2f), (4.6f, -25.8f), (1.6f, -25.8f)),
        new(PartTone.Trim, false, false, (-0.8f, -35.0f), (0.8f, -35.0f), (0.8f, -22.0f), (-0.8f, -22.0f)),
        new(PartTone.Dark, false, false, (-4.6f, -23.8f), (-3.0f, -23.8f), (-3.0f, -22.6f), (-4.6f, -22.6f)),
        new(PartTone.Dark, false, false, (3.0f, -23.8f), (4.6f, -23.8f), (4.6f, -22.6f), (3.0f, -22.6f)),
    ];

    private static readonly RigPart[] s_greathelmSide =
    [
        new(PartTone.Main, true, true, (-7.8f, -32.0f), (-4.6f, -35.8f), (4.2f, -35.8f), (8.6f, -31.0f), (8.0f, -21.4f), (-7.6f, -21.4f)),
        new(PartTone.Trim, true, false, (-7.6f, -33.6f), (1.0f, -35.8f), (-2.4f, -40.0f), (-9.6f, -37.6f)),
        new(PartTone.Dark, false, false, (0.6f, -28.0f), (8.2f, -28.0f), (8.2f, -25.0f), (0.6f, -25.0f)),
        new(PartTone.Glow, false, false, (4.0f, -27.2f), (7.0f, -27.2f), (7.0f, -25.8f), (4.0f, -25.8f)),
        new(PartTone.Dark, false, false, (4.8f, -23.8f), (6.4f, -23.8f), (6.4f, -22.6f), (4.8f, -22.6f)),
    ];

    private static readonly RigPart[] s_greathelmBack =
    [
        new(PartTone.Main, true, true, (-7.8f, -32.0f), (-4.8f, -35.8f), (4.8f, -35.8f), (7.8f, -32.0f), (7.8f, -21.4f), (-7.8f, -21.4f)),
        new(PartTone.Trim, true, false, (-2.2f, -35.6f), (2.2f, -35.6f), (1.4f, -40.0f), (-2.8f, -38.6f)),
        new(PartTone.Trim, false, false, (-0.8f, -35.0f), (0.8f, -35.0f), (0.8f, -24.0f), (-0.8f, -24.0f)),
        new(PartTone.Dark, false, false, (-7.8f, -24.4f), (7.8f, -24.4f), (7.8f, -23.0f), (-7.8f, -23.0f)),
    ];

    private static readonly RigPart[] s_crownFront =
    [
        new(PartTone.Main, true, true, (-7.6f, -29.6f), (-8.0f, -33.0f), (-2.0f, -33.6f), (2.0f, -33.6f), (8.0f, -33.0f), (7.6f, -29.6f)),
        new(PartTone.Main, true, false, (-8.0f, -32.8f), (-8.2f, -38.6f), (-3.6f, -33.2f)),
        new(PartTone.Main, true, false, (-2.8f, -33.4f), (0.0f, -40.4f), (2.8f, -33.4f)),
        new(PartTone.Main, true, false, (3.6f, -33.2f), (8.2f, -38.6f), (8.0f, -32.8f)),
        new(PartTone.Second, false, false, (-1.4f, -32.0f), (0.0f, -33.4f), (1.4f, -32.0f), (0.0f, -30.0f)),
    ];

    private static readonly RigPart[] s_crownSide =
    [
        new(PartTone.Main, true, true, (-7.2f, -29.6f), (-7.6f, -33.0f), (-2.0f, -33.6f), (3.0f, -33.6f), (8.0f, -33.2f), (7.6f, -29.6f)),
        new(PartTone.Main, true, false, (-7.6f, -32.8f), (-7.6f, -38.0f), (-3.4f, -33.2f)),
        new(PartTone.Main, true, false, (-1.6f, -33.4f), (1.6f, -40.2f), (4.0f, -33.4f)),
        new(PartTone.Main, true, false, (4.6f, -33.4f), (8.6f, -38.2f), (8.0f, -33.0f)),
        new(PartTone.Second, false, false, (4.0f, -32.0f), (5.2f, -33.2f), (6.4f, -32.0f), (5.2f, -30.2f)),
    ];

    private static readonly RigPart[] s_crownBack =
    [
        new(PartTone.Main, true, true, (-7.6f, -29.6f), (-8.0f, -33.0f), (-2.0f, -33.6f), (2.0f, -33.6f), (8.0f, -33.0f), (7.6f, -29.6f)),
        new(PartTone.Main, true, false, (-8.0f, -32.8f), (-8.2f, -38.6f), (-3.6f, -33.2f)),
        new(PartTone.Main, true, false, (-2.8f, -33.4f), (0.0f, -40.4f), (2.8f, -33.4f)),
        new(PartTone.Main, true, false, (3.6f, -33.2f), (8.2f, -38.6f), (8.0f, -32.8f)),
    ];

    private static readonly RigPart[] s_circletFront =
    [
        new(PartTone.Trim, true, false, (-8.0f, -30.4f), (-4.0f, -31.8f), (4.0f, -31.8f), (8.0f, -30.4f), (4.0f, -29.4f), (-4.0f, -29.4f)),
        new(PartTone.Main, true, false, (-2.4f, -31.4f), (0.0f, -36.4f), (2.4f, -31.4f)),
        new(PartTone.Glow, false, false, (-1.2f, -31.0f), (0.0f, -32.6f), (1.2f, -31.0f), (0.0f, -29.8f)),
    ];

    private static readonly RigPart[] s_circletSide =
    [
        new(PartTone.Trim, true, false, (-7.6f, -30.0f), (-3.0f, -31.6f), (4.0f, -32.0f), (8.0f, -31.0f), (5.0f, -29.4f), (-4.0f, -29.2f)),
        new(PartTone.Main, true, false, (3.4f, -31.6f), (7.4f, -36.0f), (8.2f, -30.8f)),
        new(PartTone.Glow, false, false, (5.4f, -31.2f), (6.4f, -32.4f), (7.4f, -31.2f), (6.4f, -30.0f)),
    ];

    private static readonly RigPart[] s_circletBack =
    [
        new(PartTone.Trim, true, false, (-8.0f, -30.4f), (-4.0f, -31.8f), (4.0f, -31.8f), (8.0f, -30.4f), (4.0f, -29.4f), (-4.0f, -29.4f)),
    ];

    private static readonly RigPart[] s_hornedFront =
    [
        new(PartTone.Second, true, false, (-6.4f, -30.8f), (-11.2f, -32.4f), (-10.0f, -35.6f), (-6.2f, -34.4f)),
        new(PartTone.Second, true, false, (-11.2f, -32.4f), (-12.6f, -40.6f), (-9.6f, -35.4f)),
        new(PartTone.Second, true, false, (6.2f, -34.4f), (10.0f, -35.6f), (11.2f, -32.4f), (6.4f, -30.8f)),
        new(PartTone.Second, true, false, (9.6f, -35.4f), (12.6f, -40.6f), (11.2f, -32.4f)),
        new(PartTone.Main, true, true, (-7.8f, -29.0f), (-7.2f, -34.0f), (-3.2f, -36.4f), (3.2f, -36.4f), (7.2f, -34.0f), (7.8f, -29.0f)),
        new(PartTone.Trim, false, false, (-8.0f, -30.6f), (8.0f, -30.6f), (8.0f, -28.6f), (-8.0f, -28.6f)),
        new(PartTone.Trim, false, false, (-0.8f, -29.0f), (0.8f, -29.0f), (0.8f, -26.6f), (-0.8f, -26.6f)),
    ];

    private static readonly RigPart[] s_hornedSide =
    [
        new(PartTone.Second, true, false, (-5.0f, -33.0f), (-10.6f, -34.6f), (-10.8f, -39.8f), (-6.4f, -35.4f)),
        new(PartTone.Main, true, true, (-7.8f, -29.0f), (-7.2f, -34.0f), (-3.2f, -36.4f), (3.2f, -36.4f), (7.2f, -34.0f), (7.8f, -29.0f)),
        new(PartTone.Second, true, false, (0.0f, -31.4f), (6.0f, -34.6f), (4.0f, -37.4f), (-1.0f, -35.0f)),
        new(PartTone.Second, true, false, (4.0f, -37.4f), (6.0f, -34.6f), (11.4f, -41.0f)),
        new(PartTone.Trim, false, false, (-8.0f, -30.6f), (8.0f, -30.6f), (8.0f, -28.6f), (-8.0f, -28.6f)),
    ];

    private static readonly RigPart[] s_hornedBack =
    [
        new(PartTone.Second, true, false, (-6.4f, -30.8f), (-11.2f, -32.4f), (-10.0f, -35.6f), (-6.2f, -34.4f)),
        new(PartTone.Second, true, false, (-11.2f, -32.4f), (-12.6f, -40.6f), (-9.6f, -35.4f)),
        new(PartTone.Second, true, false, (6.2f, -34.4f), (10.0f, -35.6f), (11.2f, -32.4f), (6.4f, -30.8f)),
        new(PartTone.Second, true, false, (9.6f, -35.4f), (12.6f, -40.6f), (11.2f, -32.4f)),
        new(PartTone.Main, true, true, (-7.8f, -29.0f), (-7.2f, -34.0f), (-3.2f, -36.4f), (3.2f, -36.4f), (7.2f, -34.0f), (7.8f, -29.0f)),
        new(PartTone.Trim, false, false, (-0.8f, -36.0f), (0.8f, -36.0f), (0.8f, -29.0f), (-0.8f, -29.0f)),
    ];

    private static readonly RigPart[] s_chitinFront =
    [
        new(PartTone.Second, true, false, (-4.2f, -35.2f), (-9.0f, -41.0f), (-2.2f, -37.0f)),
        new(PartTone.Second, true, false, (2.2f, -37.0f), (9.0f, -41.0f), (4.2f, -35.2f)),
        new(PartTone.Main, true, true, (-8.0f, -28.4f), (-8.8f, -31.8f), (-3.8f, -36.0f), (0.0f, -38.4f), (3.8f, -36.0f), (8.8f, -31.8f), (8.0f, -28.4f)),
        new(PartTone.Main, true, true, (-8.4f, -29.0f), (-5.4f, -29.0f), (-4.0f, -23.0f), (-6.2f, -21.0f), (-8.8f, -25.0f)),
        new(PartTone.Main, true, true, (8.8f, -25.0f), (6.2f, -21.0f), (4.0f, -23.0f), (5.4f, -29.0f), (8.4f, -29.0f)),
        new(PartTone.Trim, false, false, (-0.8f, -37.6f), (0.8f, -37.6f), (0.8f, -28.6f), (-0.8f, -28.6f)),
    ];

    private static readonly RigPart[] s_chitinSide =
    [
        new(PartTone.Second, true, false, (0.0f, -35.4f), (6.6f, -42.0f), (3.6f, -35.0f)),
        new(PartTone.Main, true, true, (-8.4f, -28.4f), (-9.4f, -31.0f), (-4.0f, -36.4f), (2.0f, -37.4f), (8.4f, -32.0f), (8.0f, -28.4f)),
        new(PartTone.Main, true, true, (-2.0f, -29.0f), (2.4f, -29.0f), (7.6f, -23.0f), (5.0f, -21.0f), (-1.0f, -24.0f)),
        new(PartTone.Trim, false, false, (-8.0f, -33.0f), (-2.0f, -36.6f), (2.0f, -36.6f), (-6.6f, -31.8f)),
    ];

    private static readonly RigPart[] s_chitinBack =
    [
        new(PartTone.Second, true, false, (-4.2f, -35.2f), (-9.0f, -41.0f), (-2.2f, -37.0f)),
        new(PartTone.Second, true, false, (2.2f, -37.0f), (9.0f, -41.0f), (4.2f, -35.2f)),
        new(PartTone.Main, true, true, (-8.0f, -28.4f), (-8.8f, -31.8f), (-3.8f, -36.0f), (0.0f, -38.4f), (3.8f, -36.0f), (8.8f, -31.8f), (8.0f, -28.4f)),
        new(PartTone.Main, true, true, (-8.2f, -28.8f), (8.2f, -28.8f), (6.0f, -23.0f), (0.0f, -20.6f), (-6.0f, -23.0f)),
        new(PartTone.Trim, false, false, (-0.8f, -37.6f), (0.8f, -37.6f), (0.8f, -22.0f), (-0.8f, -22.0f)),
    ];

    internal static ReadOnlySpan<RigPart> Of(ArmourStyle style, RigView view) => style switch
    {
        ArmourStyle.Cap => Pick(view, s_capFront, s_capSide, s_capBack),
        ArmourStyle.Greathelm => Pick(view, s_greathelmFront, s_greathelmSide, s_greathelmBack),
        ArmourStyle.Crown => Pick(view, s_crownFront, s_crownSide, s_crownBack),
        ArmourStyle.Circlet => Pick(view, s_circletFront, s_circletSide, s_circletBack),
        ArmourStyle.Horned => Pick(view, s_hornedFront, s_hornedSide, s_hornedBack),
        ArmourStyle.Chitin => Pick(view, s_chitinFront, s_chitinSide, s_chitinBack),
        ArmourStyle.Hood or ArmourStyle.Tunic or ArmourStyle.Jerkin or ArmourStyle.Cuirass or ArmourStyle.Scale or ArmourStyle.Robe or
            ArmourStyle.Wrap or ArmourStyle.Greaves or ArmourStyle.Plate or ArmourStyle.Skirt or ArmourStyle.Apron or ArmourStyle.Shoe or ArmourStyle.TallBoot or
            ArmourStyle.Sabaton or ArmourStyle.None or _ => Pick(view, s_hoodFront, s_hoodSide, s_hoodBack),
    };

    private static RigPart[] Pick(RigView view, RigPart[] front, RigPart[] side, RigPart[] back) => view switch
    {
        RigView.Side => side,
        RigView.Back => back,
        RigView.Front => front,
        _ => front,
    };
}
