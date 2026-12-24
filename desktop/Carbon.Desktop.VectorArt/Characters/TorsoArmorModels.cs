// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// The chest pieces, in design units on the Body bone (<see cref="Of"/>), and their sleeves and pauldrons, around the
/// shoulder pivot of an arm bone with +x away from the body (<see cref="Shoulder"/>).
/// </summary>
internal static class TorsoArmorModels
{
    private static readonly RigPart[] s_tunicFront =
    [
        new(PartTone.Main, true, true, (-6.0f, -21.4f), (6.0f, -21.4f), (7.0f, -19.0f), (7.6f, -8.2f), (-7.6f, -8.2f), (-7.0f, -19.0f)),
        new(PartTone.Dark, false, false, (-7.2f, -12.6f), (7.2f, -12.6f), (7.2f, -10.6f), (-7.2f, -10.6f)),
        new(PartTone.Second, false, false, (-3.0f, -21.4f), (3.0f, -21.4f), (0.0f, -16.6f)),
        new(PartTone.Trim, false, false, (-1.4f, -12.9f), (1.4f, -12.9f), (1.4f, -10.3f), (-1.4f, -10.3f)),
        new(PartTone.Second, false, false, (-7.5f, -9.6f), (7.5f, -9.6f), (7.5f, -8.4f), (-7.5f, -8.4f)),
    ];

    private static readonly RigPart[] s_tunicSide =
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

    private static readonly RigPart[] s_jerkinFront =
    [
        new(PartTone.Main, true, true, (-7.6f, -21.6f), (7.6f, -21.6f), (5.6f, -17.0f), (5.2f, -11.4f), (0.0f, -9.4f), (-5.2f, -11.4f), (-5.6f, -17.0f)),
        new(PartTone.Dark, false, false, (-2.0f, -21.0f), (2.0f, -21.0f), (0.9f, -12.0f), (-0.9f, -12.0f)),
        new(PartTone.Trim, false, false, (-1.6f, -18.8f), (1.6f, -18.8f), (1.6f, -17.8f), (-1.6f, -17.8f)),
        new(PartTone.Trim, false, false, (-1.4f, -15.6f), (1.4f, -15.6f), (1.4f, -14.6f), (-1.4f, -14.6f)),
        new(PartTone.Second, false, false, (-6.2f, -21.4f), (-3.6f, -21.4f), (5.2f, -12.6f), (3.2f, -11.0f)),
    ];

    private static readonly RigPart[] s_jerkinSide =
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

    private static readonly RigPart[] s_cuirassFront =
    [
        new(PartTone.Main, true, true, (-5.4f, -11.0f), (5.4f, -11.0f), (6.4f, -8.0f), (-6.4f, -8.0f)),
        new(PartTone.Main, true, true, (-8.0f, -22.0f), (8.0f, -22.0f), (7.2f, -16.4f), (4.8f, -10.0f), (-4.8f, -10.0f), (-7.2f, -16.4f)),
        new(PartTone.Light, false, false, (-5.0f, -20.6f), (5.0f, -20.6f), (3.2f, -14.2f), (-3.2f, -14.2f)),
        new(PartTone.Dark, false, false, (-0.6f, -20.6f), (0.6f, -20.6f), (0.6f, -12.6f), (-0.6f, -12.6f)),
        new(PartTone.Dark, false, false, (-5.4f, -12.0f), (5.4f, -12.0f), (5.4f, -10.4f), (-5.4f, -10.4f)),
        new(PartTone.Trim, false, false, (-1.4f, -12.9f), (1.4f, -12.9f), (1.4f, -10.3f), (-1.4f, -10.3f)),
        new(PartTone.Trim, false, false, (-5.2f, -21.8f), (5.2f, -21.8f), (5.2f, -20.6f), (-5.2f, -20.6f)),
    ];

    private static readonly RigPart[] s_cuirassSide =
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

    private static readonly RigPart[] s_scaleFront =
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

    private static readonly RigPart[] s_scaleSide =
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

    private static readonly RigPart[] s_robeFront =
    [
        new(PartTone.Main, true, true, (-5.8f, -21.8f), (5.8f, -21.8f), (7.2f, -18.0f), (9.0f, -3.8f), (-9.0f, -3.8f), (-7.2f, -18.0f)),
        new(PartTone.Second, false, false, (-4.0f, -21.6f), (4.0f, -21.6f), (0.0f, -14.0f)),
        new(PartTone.Second, false, false, (-1.2f, -15.0f), (1.2f, -15.0f), (2.0f, -4.4f), (-2.0f, -4.4f)),
        new(PartTone.Trim, false, false, (-6.8f, -13.0f), (6.8f, -13.0f), (6.8f, -11.2f), (-6.8f, -11.2f)),
        new(PartTone.Trim, false, false, (-8.8f, -5.6f), (8.8f, -5.6f), (8.8f, -4.2f), (-8.8f, -4.2f)),
        new(PartTone.Glow, false, false, (0.0f, -19.0f), (1.9f, -16.8f), (0.0f, -14.6f), (-1.9f, -16.8f)),
    ];

    private static readonly RigPart[] s_robeSide =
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

    private static readonly RigPart[] s_tunicShoulderFront =
    [
        new(PartTone.Main, true, true, (-2.2f, -1.8f), (1.4f, -2.2f), (2.8f, -0.2f), (2.6f, 2.6f), (-1.0f, 2.6f), (-2.6f, 0.4f)),
        new(PartTone.Second, false, false, (-1.0f, 1.4f), (2.7f, 1.2f), (2.6f, 2.6f), (-1.0f, 2.6f)),
    ];

    private static readonly RigPart[] s_tunicShoulderSide =
    [
        new(PartTone.Main, true, true, (-2.2f, -1.8f), (1.4f, -2.2f), (2.8f, -0.2f), (2.6f, 2.6f), (-1.0f, 2.6f), (-2.6f, 0.4f)),
        new(PartTone.Second, false, false, (-1.0f, 1.4f), (2.7f, 1.2f), (2.6f, 2.6f), (-1.0f, 2.6f)),
    ];

    private static readonly RigPart[] s_tunicShoulderBack =
    [
        new(PartTone.Main, true, true, (-2.2f, -1.8f), (1.4f, -2.2f), (2.8f, -0.2f), (2.6f, 2.6f), (-1.0f, 2.6f), (-2.6f, 0.4f)),
        new(PartTone.Second, false, false, (-1.0f, 1.4f), (2.7f, 1.2f), (2.6f, 2.6f), (-1.0f, 2.6f)),
    ];

    private static readonly RigPart[] s_jerkinShoulderFront =
    [
        new(PartTone.Second, true, true, (-2.4f, -2.0f), (2.2f, -2.0f), (3.8f, -0.2f), (2.0f, 1.0f), (-1.6f, 0.6f), (-2.8f, -0.6f)),
    ];

    private static readonly RigPart[] s_jerkinShoulderSide =
    [
        new(PartTone.Second, true, true, (-2.4f, -2.0f), (2.2f, -2.0f), (3.8f, -0.2f), (2.0f, 1.0f), (-1.6f, 0.6f), (-2.8f, -0.6f)),
    ];

    private static readonly RigPart[] s_jerkinShoulderBack =
    [
        new(PartTone.Second, true, true, (-2.4f, -2.0f), (2.2f, -2.0f), (3.8f, -0.2f), (2.0f, 1.0f), (-1.6f, 0.6f), (-2.8f, -0.6f)),
    ];

    private static readonly RigPart[] s_cuirassShoulderFront =
    [
        new(PartTone.Main, true, true, (-3.2f, 1.6f), (-3.4f, -2.0f), (-1.2f, -4.0f), (2.4f, -3.8f), (4.8f, -1.4f), (4.6f, 2.2f)),
        new(PartTone.Trim, false, false, (-3.2f, 0.6f), (4.7f, 1.0f), (4.6f, 2.2f), (-3.2f, 1.6f)),
    ];

    private static readonly RigPart[] s_cuirassShoulderSide =
    [
        new(PartTone.Main, true, true, (-3.2f, 1.6f), (-3.4f, -2.0f), (-1.2f, -4.0f), (2.4f, -3.8f), (4.8f, -1.4f), (4.6f, 2.2f)),
        new(PartTone.Trim, false, false, (-3.2f, 0.6f), (4.7f, 1.0f), (4.6f, 2.2f), (-3.2f, 1.6f)),
    ];

    private static readonly RigPart[] s_cuirassShoulderBack =
    [
        new(PartTone.Main, true, true, (-3.2f, 1.6f), (-3.4f, -2.0f), (-1.2f, -4.0f), (2.4f, -3.8f), (4.8f, -1.4f), (4.6f, 2.2f)),
        new(PartTone.Trim, false, false, (-3.2f, 0.6f), (4.7f, 1.0f), (4.6f, 2.2f), (-3.2f, 1.6f)),
    ];

    private static readonly RigPart[] s_scaleShoulderFront =
    [
        new(PartTone.Trim, true, false, (0.4f, -2.4f), (5.8f, -6.8f), (4.0f, -0.6f)),
        new(PartTone.Second, true, true, (-2.8f, 1.0f), (-2.4f, -2.2f), (1.6f, -3.0f), (3.8f, -1.0f), (3.4f, 1.6f), (0.0f, 2.4f)),
    ];

    private static readonly RigPart[] s_scaleShoulderSide =
    [
        new(PartTone.Trim, true, false, (0.4f, -2.4f), (5.8f, -6.8f), (4.0f, -0.6f)),
        new(PartTone.Second, true, true, (-2.8f, 1.0f), (-2.4f, -2.2f), (1.6f, -3.0f), (3.8f, -1.0f), (3.4f, 1.6f), (0.0f, 2.4f)),
    ];

    private static readonly RigPart[] s_scaleShoulderBack =
    [
        new(PartTone.Trim, true, false, (0.4f, -2.4f), (5.8f, -6.8f), (4.0f, -0.6f)),
        new(PartTone.Second, true, true, (-2.8f, 1.0f), (-2.4f, -2.2f), (1.6f, -3.0f), (3.8f, -1.0f), (3.4f, 1.6f), (0.0f, 2.4f)),
    ];

    private static readonly RigPart[] s_robeShoulderFront =
    [
        new(PartTone.Main, true, true, (-1.8f, -2.0f), (1.8f, -1.8f), (4.8f, 6.8f), (1.8f, 8.4f), (-1.8f, 7.2f), (-2.4f, 1.0f)),
        new(PartTone.Trim, false, false, (-1.9f, 5.8f), (4.4f, 5.6f), (4.8f, 6.8f), (-1.8f, 7.2f)),
    ];

    private static readonly RigPart[] s_robeShoulderSide =
    [
        new(PartTone.Main, true, true, (-1.8f, -2.0f), (1.8f, -1.8f), (4.8f, 6.8f), (1.8f, 8.4f), (-1.8f, 7.2f), (-2.4f, 1.0f)),
        new(PartTone.Trim, false, false, (-1.9f, 5.8f), (4.4f, 5.6f), (4.8f, 6.8f), (-1.8f, 7.2f)),
    ];

    private static readonly RigPart[] s_robeShoulderBack =
    [
        new(PartTone.Main, true, true, (-1.8f, -2.0f), (1.8f, -1.8f), (4.8f, 6.8f), (1.8f, 8.4f), (-1.8f, 7.2f), (-2.4f, 1.0f)),
        new(PartTone.Trim, false, false, (-1.9f, 5.8f), (4.4f, 5.6f), (4.8f, 6.8f), (-1.8f, 7.2f)),
    ];

    internal static ReadOnlySpan<RigPart> Of(ArmourStyle style, RigView view) => style switch
    {
        ArmourStyle.Jerkin => Pick(view, s_jerkinFront, s_jerkinSide, s_jerkinBack),
        ArmourStyle.Cuirass => Pick(view, s_cuirassFront, s_cuirassSide, s_cuirassBack),
        ArmourStyle.Scale => Pick(view, s_scaleFront, s_scaleSide, s_scaleBack),
        ArmourStyle.Robe => Pick(view, s_robeFront, s_robeSide, s_robeBack),
        ArmourStyle.Tunic or ArmourStyle.Cap or ArmourStyle.Hood or ArmourStyle.Greathelm or ArmourStyle.Crown or ArmourStyle.Circlet or
            ArmourStyle.Horned or ArmourStyle.Chitin or ArmourStyle.Wrap or ArmourStyle.Greaves or ArmourStyle.Plate or
            ArmourStyle.Shoe or ArmourStyle.TallBoot or ArmourStyle.Sabaton or ArmourStyle.None or _ => Pick(view, s_tunicFront, s_tunicSide, s_tunicBack),
    };

    internal static ReadOnlySpan<RigPart> Shoulder(ArmourStyle style, RigView view) => style switch
    {
        ArmourStyle.Jerkin => Pick(view, s_jerkinShoulderFront, s_jerkinShoulderSide, s_jerkinShoulderBack),
        ArmourStyle.Cuirass => Pick(view, s_cuirassShoulderFront, s_cuirassShoulderSide, s_cuirassShoulderBack),
        ArmourStyle.Scale => Pick(view, s_scaleShoulderFront, s_scaleShoulderSide, s_scaleShoulderBack),
        ArmourStyle.Robe => Pick(view, s_robeShoulderFront, s_robeShoulderSide, s_robeShoulderBack),
        ArmourStyle.Tunic or ArmourStyle.Cap or ArmourStyle.Hood or ArmourStyle.Greathelm or ArmourStyle.Crown or ArmourStyle.Circlet or
            ArmourStyle.Horned or ArmourStyle.Chitin or ArmourStyle.Wrap or ArmourStyle.Greaves or ArmourStyle.Plate or
            ArmourStyle.Shoe or ArmourStyle.TallBoot or ArmourStyle.Sabaton or ArmourStyle.None or _ => Pick(view, s_tunicShoulderFront, s_tunicShoulderSide, s_tunicShoulderBack),
    };

    private static RigPart[] Pick(RigView view, RigPart[] front, RigPart[] side, RigPart[] back) => view switch
    {
        RigView.Side => side,
        RigView.Back => back,
        RigView.Front => front,
        _ => front,
    };
}
