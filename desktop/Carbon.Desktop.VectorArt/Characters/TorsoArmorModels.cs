// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// The chest pieces, in design units on the Body bone (<see cref="Of"/>), and their sleeves and pauldrons, around the
/// shoulder pivot of an arm bone with +x away from the body (<see cref="Shoulder"/>).
/// </summary>
internal static class TorsoArmorModels
{
    private static readonly RigPart[] s_tunicFrontSide =
    [
        new(PartTone.Main, true, true, (-6.0f, -21.4f), (6.0f, -21.4f), (7.0f, -19.0f), (7.6f, -8.2f), (-7.6f, -8.2f), (-7.0f, -19.0f)),
        new(PartTone.Dark, false, false, (-7.2f, -12.6f), (7.2f, -12.6f), (7.2f, -10.6f), (-7.2f, -10.6f)),
        new(PartTone.Second, false, false, (-3.0f, -21.4f), (3.0f, -21.4f), (0.0f, -16.6f)),
        new(PartTone.Trim, false, false, (-1.4f, -12.9f), (1.4f, -12.9f), (1.4f, -10.3f), (-1.4f, -10.3f)),
        new(PartTone.Second, false, false, (-7.5f, -9.6f), (7.5f, -9.6f), (7.5f, -8.4f), (-7.5f, -8.4f)),
    ];

    private static readonly RigPart[] s_tunicBack =
    [
        new(PartTone.Main, true, true, (-6.0f, -21.4f), (6.0f, -21.4f), (7.0f, -19.0f), (7.6f, -8.2f), (-7.6f, -8.2f), (-7.0f, -19.0f)),
        new(PartTone.Dark, false, false, (-7.2f, -12.6f), (7.2f, -12.6f), (7.2f, -10.6f), (-7.2f, -10.6f)),
        new(PartTone.Second, false, false, (-7.5f, -9.6f), (7.5f, -9.6f), (7.5f, -8.4f), (-7.5f, -8.4f)),
    ];

    private static readonly RigPart[] s_jerkinFrontSide =
    [
        new(PartTone.Main, true, true, (-7.6f, -21.6f), (7.6f, -21.6f), (5.6f, -17.0f), (5.2f, -11.4f), (0.0f, -9.4f), (-5.2f, -11.4f), (-5.6f, -17.0f)),
        new(PartTone.Dark, false, false, (-2.0f, -21.0f), (2.0f, -21.0f), (0.9f, -12.0f), (-0.9f, -12.0f)),
        new(PartTone.Trim, false, false, (-1.6f, -18.8f), (1.6f, -18.8f), (1.6f, -17.8f), (-1.6f, -17.8f)),
        new(PartTone.Trim, false, false, (-1.4f, -15.6f), (1.4f, -15.6f), (1.4f, -14.6f), (-1.4f, -14.6f)),
        new(PartTone.Second, false, false, (-6.2f, -21.4f), (-3.6f, -21.4f), (5.2f, -12.6f), (3.2f, -11.0f)),
    ];

    private static readonly RigPart[] s_jerkinBack =
    [
        new(PartTone.Main, true, true, (-7.6f, -21.6f), (7.6f, -21.6f), (5.6f, -17.0f), (5.2f, -11.4f), (0.0f, -9.4f), (-5.2f, -11.4f), (-5.6f, -17.0f)),
        new(PartTone.Second, false, false, (3.6f, -21.4f), (6.2f, -21.4f), (-3.2f, -11.0f), (-5.2f, -12.6f)),
    ];

    private static readonly RigPart[] s_cuirassFrontSide =
    [
        new(PartTone.Main, true, true, (-5.4f, -11.0f), (5.4f, -11.0f), (6.4f, -8.0f), (-6.4f, -8.0f)),
        new(PartTone.Main, true, true, (-8.0f, -22.0f), (8.0f, -22.0f), (7.2f, -16.4f), (4.8f, -10.0f), (-4.8f, -10.0f), (-7.2f, -16.4f)),
        new(PartTone.Light, false, false, (-5.0f, -20.6f), (5.0f, -20.6f), (3.2f, -14.2f), (-3.2f, -14.2f)),
        new(PartTone.Dark, false, false, (-0.6f, -20.6f), (0.6f, -20.6f), (0.6f, -12.6f), (-0.6f, -12.6f)),
        new(PartTone.Dark, false, false, (-5.4f, -12.0f), (5.4f, -12.0f), (5.4f, -10.4f), (-5.4f, -10.4f)),
        new(PartTone.Trim, false, false, (-1.4f, -12.9f), (1.4f, -12.9f), (1.4f, -10.3f), (-1.4f, -10.3f)),
        new(PartTone.Trim, false, false, (-5.2f, -21.8f), (5.2f, -21.8f), (5.2f, -20.6f), (-5.2f, -20.6f)),
    ];

    private static readonly RigPart[] s_cuirassBack =
    [
        new(PartTone.Main, true, true, (-5.4f, -11.0f), (5.4f, -11.0f), (6.4f, -8.0f), (-6.4f, -8.0f)),
        new(PartTone.Main, true, true, (-8.0f, -22.0f), (8.0f, -22.0f), (7.2f, -16.4f), (4.8f, -10.0f), (-4.8f, -10.0f), (-7.2f, -16.4f)),
        new(PartTone.Dark, false, false, (-0.6f, -20.6f), (0.6f, -20.6f), (0.6f, -12.6f), (-0.6f, -12.6f)),
        new(PartTone.Dark, false, false, (-5.4f, -12.0f), (5.4f, -12.0f), (5.4f, -10.4f), (-5.4f, -10.4f)),
    ];

    private static readonly RigPart[] s_scaleFrontSide =
    [
        new(PartTone.Main, true, false, (-7.0f, -12.0f), (-2.8f, -10.2f), (-5.4f, -5.8f)),
        new(PartTone.Main, true, false, (-2.4f, -10.0f), (2.4f, -10.0f), (0.0f, -5.2f)),
        new(PartTone.Main, true, false, (5.4f, -5.8f), (2.8f, -10.2f), (7.0f, -12.0f)),
        new(PartTone.Main, true, true, (-7.4f, -21.6f), (7.4f, -21.6f), (7.0f, -11.6f), (3.4f, -9.4f), (-3.4f, -9.4f), (-7.0f, -11.6f)),
        new(PartTone.Second, false, false, (-5.6f, -18.4f), (-3.6f, -16.4f), (-1.6f, -18.4f), (-3.6f, -17.6f)),
        new(PartTone.Second, false, false, (1.6f, -18.4f), (3.6f, -16.4f), (5.6f, -18.4f), (3.6f, -17.6f)),
        new(PartTone.Second, false, false, (-2.0f, -15.4f), (0.0f, -13.4f), (2.0f, -15.4f), (0.0f, -14.6f)),
        new(PartTone.Second, false, false, (-5.8f, -13.6f), (-4.0f, -11.8f), (-2.2f, -13.6f), (-4.0f, -12.8f)),
        new(PartTone.Second, false, false, (2.2f, -13.6f), (4.0f, -11.8f), (5.8f, -13.6f), (4.0f, -12.8f)),
        new(PartTone.Trim, false, false, (-4.0f, -21.6f), (4.0f, -21.6f), (0.0f, -18.4f)),
    ];

    private static readonly RigPart[] s_scaleBack =
    [
        new(PartTone.Main, true, false, (-7.0f, -12.0f), (-2.8f, -10.2f), (-5.4f, -5.8f)),
        new(PartTone.Main, true, false, (-2.4f, -10.0f), (2.4f, -10.0f), (0.0f, -5.2f)),
        new(PartTone.Main, true, false, (5.4f, -5.8f), (2.8f, -10.2f), (7.0f, -12.0f)),
        new(PartTone.Main, true, true, (-7.4f, -21.6f), (7.4f, -21.6f), (7.0f, -11.6f), (3.4f, -9.4f), (-3.4f, -9.4f), (-7.0f, -11.6f)),
        new(PartTone.Second, false, false, (-5.6f, -18.4f), (-3.6f, -16.4f), (-1.6f, -18.4f), (-3.6f, -17.6f)),
        new(PartTone.Second, false, false, (1.6f, -18.4f), (3.6f, -16.4f), (5.6f, -18.4f), (3.6f, -17.6f)),
        new(PartTone.Second, false, false, (-2.0f, -15.4f), (0.0f, -13.4f), (2.0f, -15.4f), (0.0f, -14.6f)),
        new(PartTone.Second, false, false, (-5.8f, -13.6f), (-4.0f, -11.8f), (-2.2f, -13.6f), (-4.0f, -12.8f)),
        new(PartTone.Second, false, false, (2.2f, -13.6f), (4.0f, -11.8f), (5.8f, -13.6f), (4.0f, -12.8f)),
    ];

    private static readonly RigPart[] s_robeFrontSide =
    [
        new(PartTone.Main, true, true, (-5.8f, -21.8f), (5.8f, -21.8f), (7.2f, -18.0f), (9.0f, -3.8f), (-9.0f, -3.8f), (-7.2f, -18.0f)),
        new(PartTone.Second, false, false, (-4.0f, -21.6f), (4.0f, -21.6f), (0.0f, -14.0f)),
        new(PartTone.Second, false, false, (-1.2f, -15.0f), (1.2f, -15.0f), (2.0f, -4.4f), (-2.0f, -4.4f)),
        new(PartTone.Trim, false, false, (-6.8f, -13.0f), (6.8f, -13.0f), (6.8f, -11.2f), (-6.8f, -11.2f)),
        new(PartTone.Trim, false, false, (-8.8f, -5.6f), (8.8f, -5.6f), (8.8f, -4.2f), (-8.8f, -4.2f)),
        new(PartTone.Glow, false, false, (0.0f, -19.0f), (1.9f, -16.8f), (0.0f, -14.6f), (-1.9f, -16.8f)),
    ];

    private static readonly RigPart[] s_robeBack =
    [
        new(PartTone.Main, true, true, (-5.8f, -21.8f), (5.8f, -21.8f), (7.2f, -18.0f), (9.0f, -3.8f), (-9.0f, -3.8f), (-7.2f, -18.0f)),
        new(PartTone.Trim, false, false, (-6.8f, -13.0f), (6.8f, -13.0f), (6.8f, -11.2f), (-6.8f, -11.2f)),
        new(PartTone.Trim, false, false, (-8.8f, -5.6f), (8.8f, -5.6f), (8.8f, -4.2f), (-8.8f, -4.2f)),
        new(PartTone.Second, false, false, (-0.6f, -20.6f), (0.6f, -20.6f), (0.6f, -4.4f), (-0.6f, -4.4f)),
    ];

    private static readonly RigPart[] s_tunicShoulderFrontSideBack =
    [
        new(PartTone.Main, true, true, (-2.2f, -1.8f), (1.4f, -2.2f), (2.8f, -0.2f), (2.6f, 2.6f), (-1.0f, 2.6f), (-2.6f, 0.4f)),
        new(PartTone.Second, false, false, (-1.0f, 1.4f), (2.7f, 1.2f), (2.6f, 2.6f), (-1.0f, 2.6f)),
    ];

    private static readonly RigPart[] s_jerkinShoulderFrontSideBack =
    [
        new(PartTone.Second, true, true, (-2.4f, -2.0f), (2.2f, -2.0f), (3.8f, -0.2f), (2.0f, 1.0f), (-1.6f, 0.6f), (-2.8f, -0.6f)),
    ];

    private static readonly RigPart[] s_cuirassShoulderFrontSideBack =
    [
        new(PartTone.Main, true, true, (-3.2f, 1.6f), (-3.4f, -2.0f), (-1.2f, -4.0f), (2.4f, -3.8f), (4.8f, -1.4f), (4.6f, 2.2f)),
        new(PartTone.Trim, false, false, (-3.2f, 0.6f), (4.7f, 1.0f), (4.6f, 2.2f), (-3.2f, 1.6f)),
    ];

    private static readonly RigPart[] s_scaleShoulderFrontSideBack =
    [
        new(PartTone.Trim, true, false, (0.4f, -2.4f), (5.8f, -6.8f), (4.0f, -0.6f)),
        new(PartTone.Second, true, true, (-2.8f, 1.0f), (-2.4f, -2.2f), (1.6f, -3.0f), (3.8f, -1.0f), (3.4f, 1.6f), (0.0f, 2.4f)),
    ];

    private static readonly RigPart[] s_robeShoulderFrontSideBack =
    [
        new(PartTone.Main, true, true, (-1.8f, -2.0f), (1.8f, -1.8f), (4.8f, 6.8f), (1.8f, 8.4f), (-1.8f, 7.2f), (-2.4f, 1.0f)),
        new(PartTone.Trim, false, false, (-1.9f, 5.8f), (4.4f, 5.6f), (4.8f, 6.8f), (-1.8f, 7.2f)),
    ];

    internal static ReadOnlySpan<RigPart> Of(ArmourStyle style, RigView view) => style switch
    {
        ArmourStyle.Jerkin => Pick(view, s_jerkinFrontSide, s_jerkinFrontSide, s_jerkinBack),
        ArmourStyle.Cuirass => Pick(view, s_cuirassFrontSide, s_cuirassFrontSide, s_cuirassBack),
        ArmourStyle.Scale => Pick(view, s_scaleFrontSide, s_scaleFrontSide, s_scaleBack),
        ArmourStyle.Robe => Pick(view, s_robeFrontSide, s_robeFrontSide, s_robeBack),
        ArmourStyle.Tunic or ArmourStyle.Cap or ArmourStyle.Hood or ArmourStyle.Greathelm or ArmourStyle.Crown or ArmourStyle.Circlet or
            ArmourStyle.Horned or ArmourStyle.Chitin or ArmourStyle.Wrap or ArmourStyle.Greaves or ArmourStyle.Plate or
            ArmourStyle.Shoe or ArmourStyle.TallBoot or ArmourStyle.Sabaton or ArmourStyle.None or _ => Pick(view, s_tunicFrontSide, s_tunicFrontSide, s_tunicBack),
    };

    internal static ReadOnlySpan<RigPart> Shoulder(ArmourStyle style, RigView view) => style switch
    {
        ArmourStyle.Jerkin => Pick(view, s_jerkinShoulderFrontSideBack, s_jerkinShoulderFrontSideBack, s_jerkinShoulderFrontSideBack),
        ArmourStyle.Cuirass => Pick(view, s_cuirassShoulderFrontSideBack, s_cuirassShoulderFrontSideBack, s_cuirassShoulderFrontSideBack),
        ArmourStyle.Scale => Pick(view, s_scaleShoulderFrontSideBack, s_scaleShoulderFrontSideBack, s_scaleShoulderFrontSideBack),
        ArmourStyle.Robe => Pick(view, s_robeShoulderFrontSideBack, s_robeShoulderFrontSideBack, s_robeShoulderFrontSideBack),
        ArmourStyle.Tunic or ArmourStyle.Cap or ArmourStyle.Hood or ArmourStyle.Greathelm or ArmourStyle.Crown or ArmourStyle.Circlet or
            ArmourStyle.Horned or ArmourStyle.Chitin or ArmourStyle.Wrap or ArmourStyle.Greaves or ArmourStyle.Plate or
            ArmourStyle.Shoe or ArmourStyle.TallBoot or ArmourStyle.Sabaton or ArmourStyle.None or _ => Pick(view, s_tunicShoulderFrontSideBack, s_tunicShoulderFrontSideBack, s_tunicShoulderFrontSideBack),
    };

    private static RigPart[] Pick(RigView view, RigPart[] front, RigPart[] side, RigPart[] back) => view switch
    {
        RigView.Side => side,
        RigView.Back => back,
        RigView.Front => front,
        _ => front,
    };
}
