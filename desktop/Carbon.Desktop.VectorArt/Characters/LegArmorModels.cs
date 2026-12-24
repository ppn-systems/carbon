// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// The leg and foot pieces, in design units around a leg's centre line, +x away from the body (front view) or forward.
/// </summary>
internal static class LegArmorModels
{
    private static readonly RigPart[] s_wrapLegFront =
    [
        new(PartTone.Main, true, true, (-2.0f, -10.0f), (2.0f, -10.0f), (2.5f, -7.0f), (2.1f, -3.6f), (-2.1f, -3.6f), (-2.5f, -7.0f)),
        new(PartTone.Trim, false, false, (-2.3f, -8.2f), (2.3f, -9.4f), (2.4f, -8.2f), (-2.4f, -7.0f)),
        new(PartTone.Trim, false, false, (-2.3f, -5.4f), (2.3f, -6.6f), (2.3f, -5.4f), (-2.2f, -4.2f)),
    ];

    private static readonly RigPart[] s_wrapLegSide =
    [
        new(PartTone.Main, true, true, (-2.0f, -10.0f), (2.0f, -10.0f), (2.5f, -7.0f), (2.1f, -3.6f), (-2.1f, -3.6f), (-2.5f, -7.0f)),
        new(PartTone.Trim, false, false, (-2.3f, -8.2f), (2.3f, -9.4f), (2.4f, -8.2f), (-2.4f, -7.0f)),
        new(PartTone.Trim, false, false, (-2.3f, -5.4f), (2.3f, -6.6f), (2.3f, -5.4f), (-2.2f, -4.2f)),
    ];

    private static readonly RigPart[] s_wrapLegBack =
    [
        new(PartTone.Main, true, true, (-2.0f, -10.0f), (2.0f, -10.0f), (2.5f, -7.0f), (2.1f, -3.6f), (-2.1f, -3.6f), (-2.5f, -7.0f)),
        new(PartTone.Trim, false, false, (-2.3f, -8.2f), (2.3f, -9.4f), (2.4f, -8.2f), (-2.4f, -7.0f)),
        new(PartTone.Trim, false, false, (-2.3f, -5.4f), (2.3f, -6.6f), (2.3f, -5.4f), (-2.2f, -4.2f)),
    ];

    private static readonly RigPart[] s_greavesLegFront =
    [
        new(PartTone.Main, true, true, (-2.4f, -7.8f), (0.0f, -11.0f), (2.4f, -7.8f), (2.8f, -3.4f), (0.0f, -2.6f), (-2.8f, -3.4f)),
        new(PartTone.Trim, false, false, (-1.3f, -7.6f), (0.0f, -9.2f), (1.3f, -7.6f), (0.0f, -6.2f)),
    ];

    private static readonly RigPart[] s_greavesLegSide =
    [
        new(PartTone.Main, true, true, (-2.4f, -7.8f), (0.0f, -11.0f), (2.4f, -7.8f), (2.8f, -3.4f), (0.0f, -2.6f), (-2.8f, -3.4f)),
        new(PartTone.Trim, false, false, (-1.3f, -7.6f), (0.0f, -9.2f), (1.3f, -7.6f), (0.0f, -6.2f)),
    ];

    private static readonly RigPart[] s_greavesLegBack =
    [
        new(PartTone.Main, true, true, (-2.4f, -7.8f), (0.0f, -11.0f), (2.4f, -7.8f), (2.8f, -3.4f), (0.0f, -2.6f), (-2.8f, -3.4f)),
        new(PartTone.Trim, false, false, (-1.3f, -7.6f), (0.0f, -9.2f), (1.3f, -7.6f), (0.0f, -6.2f)),
    ];

    private static readonly RigPart[] s_plateLegFront =
    [
        new(PartTone.Main, true, true, (-3.1f, -11.0f), (3.1f, -11.0f), (3.7f, -7.4f), (2.9f, -3.2f), (-2.9f, -3.2f), (-3.7f, -7.4f)),
        new(PartTone.Trim, false, false, (-3.3f, -7.4f), (3.3f, -7.4f), (3.3f, -5.6f), (-3.3f, -5.6f)),
    ];

    private static readonly RigPart[] s_plateLegSide =
    [
        new(PartTone.Main, true, true, (-3.1f, -11.0f), (3.1f, -11.0f), (3.7f, -7.4f), (2.9f, -3.2f), (-2.9f, -3.2f), (-3.7f, -7.4f)),
        new(PartTone.Trim, false, false, (-3.3f, -7.4f), (3.3f, -7.4f), (3.3f, -5.6f), (-3.3f, -5.6f)),
    ];

    private static readonly RigPart[] s_plateLegBack =
    [
        new(PartTone.Main, true, true, (-3.1f, -11.0f), (3.1f, -11.0f), (3.7f, -7.4f), (2.9f, -3.2f), (-2.9f, -3.2f), (-3.7f, -7.4f)),
        new(PartTone.Trim, false, false, (-3.3f, -7.4f), (3.3f, -7.4f), (3.3f, -5.6f), (-3.3f, -5.6f)),
    ];

    private static readonly RigPart[] s_shoeFootFront =
    [
        new(PartTone.Main, true, true, (-2.4f, -2.8f), (1.4f, -3.0f), (3.2f, -1.4f), (3.0f, 0.7f), (-2.4f, 0.7f), (-3.0f, -1.0f)),
        new(PartTone.Trim, false, false, (-2.2f, -3.0f), (1.4f, -3.0f), (1.4f, -2.0f), (-2.2f, -2.0f)),
    ];

    private static readonly RigPart[] s_shoeFootSide =
    [
        new(PartTone.Main, true, true, (-2.4f, -2.8f), (1.4f, -3.0f), (3.2f, -1.4f), (3.0f, 0.7f), (-2.4f, 0.7f), (-3.0f, -1.0f)),
        new(PartTone.Trim, false, false, (-2.2f, -3.0f), (1.4f, -3.0f), (1.4f, -2.0f), (-2.2f, -2.0f)),
    ];

    private static readonly RigPart[] s_shoeFootBack =
    [
        new(PartTone.Main, true, true, (-2.4f, -2.8f), (1.4f, -3.0f), (3.2f, -1.4f), (3.0f, 0.7f), (-2.4f, 0.7f), (-3.0f, -1.0f)),
    ];

    private static readonly RigPart[] s_tallBootFootFront =
    [
        new(PartTone.Main, true, true, (-2.3f, -6.8f), (2.3f, -6.8f), (2.6f, -2.8f), (3.6f, -0.8f), (3.2f, 0.7f), (-2.8f, 0.7f)),
        new(PartTone.Trim, true, false, (-2.9f, -7.4f), (2.9f, -7.4f), (2.7f, -5.6f), (-2.7f, -5.6f)),
    ];

    private static readonly RigPart[] s_tallBootFootSide =
    [
        new(PartTone.Main, true, true, (-2.3f, -6.8f), (2.3f, -6.8f), (2.6f, -2.8f), (3.6f, -0.8f), (3.2f, 0.7f), (-2.8f, 0.7f)),
        new(PartTone.Trim, true, false, (-2.9f, -7.4f), (2.9f, -7.4f), (2.7f, -5.6f), (-2.7f, -5.6f)),
    ];

    private static readonly RigPart[] s_tallBootFootBack =
    [
        new(PartTone.Main, true, true, (-2.3f, -6.8f), (2.3f, -6.8f), (2.6f, -2.8f), (3.6f, -0.8f), (3.2f, 0.7f), (-2.8f, 0.7f)),
        new(PartTone.Trim, true, false, (-2.9f, -7.4f), (2.9f, -7.4f), (2.7f, -5.6f), (-2.7f, -5.6f)),
    ];

    private static readonly RigPart[] s_sabatonFootFront =
    [
        new(PartTone.Main, true, true, (-2.5f, -5.0f), (2.3f, -5.0f), (3.2f, -2.4f), (5.0f, 0.7f), (-2.8f, 0.7f), (-3.3f, -2.0f)),
        new(PartTone.Trim, false, false, (2.4f, -1.8f), (3.6f, -1.8f), (5.0f, 0.7f), (2.4f, 0.7f)),
        new(PartTone.Dark, false, false, (-2.8f, -3.6f), (2.6f, -3.6f), (2.6f, -2.6f), (-2.8f, -2.6f)),
    ];

    private static readonly RigPart[] s_sabatonFootSide =
    [
        new(PartTone.Main, true, true, (-2.5f, -5.0f), (2.3f, -5.0f), (3.2f, -2.4f), (5.0f, 0.7f), (-2.8f, 0.7f), (-3.3f, -2.0f)),
        new(PartTone.Trim, false, false, (2.4f, -1.8f), (3.6f, -1.8f), (5.0f, 0.7f), (2.4f, 0.7f)),
        new(PartTone.Dark, false, false, (-2.8f, -3.6f), (2.6f, -3.6f), (2.6f, -2.6f), (-2.8f, -2.6f)),
    ];

    private static readonly RigPart[] s_sabatonFootBack =
    [
        new(PartTone.Main, true, true, (-2.5f, -5.0f), (2.3f, -5.0f), (3.2f, -2.4f), (5.0f, 0.7f), (-2.8f, 0.7f), (-3.3f, -2.0f)),
        new(PartTone.Dark, false, false, (-2.8f, -3.6f), (2.6f, -3.6f), (2.6f, -2.6f), (-2.8f, -2.6f)),
    ];

    internal static ReadOnlySpan<RigPart> Leg(ArmourStyle style, RigView view) => style switch
    {
        ArmourStyle.Greaves => Pick(view, s_greavesLegFront, s_greavesLegSide, s_greavesLegBack),
        ArmourStyle.Plate => Pick(view, s_plateLegFront, s_plateLegSide, s_plateLegBack),
        ArmourStyle.Wrap or ArmourStyle.Cap or ArmourStyle.Hood or ArmourStyle.Greathelm or ArmourStyle.Crown or ArmourStyle.Circlet or
            ArmourStyle.Horned or ArmourStyle.Chitin or ArmourStyle.Tunic or ArmourStyle.Jerkin or ArmourStyle.Cuirass or
            ArmourStyle.Scale or ArmourStyle.Robe or ArmourStyle.Shoe or ArmourStyle.TallBoot or ArmourStyle.Sabaton or ArmourStyle.None or _ => Pick(view, s_wrapLegFront, s_wrapLegSide, s_wrapLegBack),
    };

    internal static ReadOnlySpan<RigPart> Foot(ArmourStyle style, RigView view) => style switch
    {
        ArmourStyle.TallBoot => Pick(view, s_tallBootFootFront, s_tallBootFootSide, s_tallBootFootBack),
        ArmourStyle.Sabaton => Pick(view, s_sabatonFootFront, s_sabatonFootSide, s_sabatonFootBack),
        ArmourStyle.Shoe or ArmourStyle.Cap or ArmourStyle.Hood or ArmourStyle.Greathelm or ArmourStyle.Crown or ArmourStyle.Circlet or
            ArmourStyle.Horned or ArmourStyle.Chitin or ArmourStyle.Tunic or ArmourStyle.Jerkin or ArmourStyle.Cuirass or
            ArmourStyle.Scale or ArmourStyle.Robe or ArmourStyle.Wrap or ArmourStyle.Greaves or ArmourStyle.Plate or ArmourStyle.None or _ => Pick(view, s_shoeFootFront, s_shoeFootSide, s_shoeFootBack),
    };

    private static RigPart[] Pick(RigView view, RigPart[] front, RigPart[] side, RigPart[] back) => view switch
    {
        RigView.Side => side,
        RigView.Back => back,
        RigView.Front => front,
        _ => front,
    };
}
