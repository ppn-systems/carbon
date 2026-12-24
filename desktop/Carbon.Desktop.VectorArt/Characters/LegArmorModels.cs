// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// The leg and foot pieces, in design units around a leg's centre line, +x away from the body (front view) or forward.
/// </summary>
internal static class LegArmorModels
{
    private static readonly RigPart[] s_wrapLegFrontSideBack =
    [
        new(PartTone.Main, true, true, (-2.0f, -10.0f), (2.0f, -10.0f), (2.5f, -7.0f), (2.1f, -3.6f), (-2.1f, -3.6f), (-2.5f, -7.0f)),
        new(PartTone.Trim, false, false, (-2.3f, -8.2f), (2.3f, -9.4f), (2.4f, -8.2f), (-2.4f, -7.0f)),
        new(PartTone.Trim, false, false, (-2.3f, -5.4f), (2.3f, -6.6f), (2.3f, -5.4f), (-2.2f, -4.2f)),
    ];

    private static readonly RigPart[] s_greavesLegFrontSideBack =
    [
        new(PartTone.Main, true, true, (-2.4f, -7.8f), (0.0f, -11.0f), (2.4f, -7.8f), (2.8f, -3.4f), (0.0f, -2.6f), (-2.8f, -3.4f)),
        new(PartTone.Trim, false, false, (-1.3f, -7.6f), (0.0f, -9.2f), (1.3f, -7.6f), (0.0f, -6.2f)),
    ];

    private static readonly RigPart[] s_plateLegFrontSideBack =
    [
        new(PartTone.Main, true, true, (-3.1f, -11.0f), (3.1f, -11.0f), (3.7f, -7.4f), (2.9f, -3.2f), (-2.9f, -3.2f), (-3.7f, -7.4f)),
        new(PartTone.Trim, false, false, (-3.3f, -7.4f), (3.3f, -7.4f), (3.3f, -5.6f), (-3.3f, -5.6f)),
    ];

    private static readonly RigPart[] s_shoeFootFrontSide =
    [
        new(PartTone.Main, true, true, (-2.4f, -2.8f), (1.4f, -3.0f), (3.2f, -1.4f), (3.0f, 0.7f), (-2.4f, 0.7f), (-3.0f, -1.0f)),
        new(PartTone.Trim, false, false, (-2.2f, -3.0f), (1.4f, -3.0f), (1.4f, -2.0f), (-2.2f, -2.0f)),
    ];

    private static readonly RigPart[] s_shoeFootBack =
    [
        new(PartTone.Main, true, true, (-2.4f, -2.8f), (1.4f, -3.0f), (3.2f, -1.4f), (3.0f, 0.7f), (-2.4f, 0.7f), (-3.0f, -1.0f)),
    ];

    private static readonly RigPart[] s_tallBootFootFrontSideBack =
    [
        new(PartTone.Main, true, true, (-2.3f, -6.8f), (2.3f, -6.8f), (2.6f, -2.8f), (3.6f, -0.8f), (3.2f, 0.7f), (-2.8f, 0.7f)),
        new(PartTone.Trim, true, false, (-2.9f, -7.4f), (2.9f, -7.4f), (2.7f, -5.6f), (-2.7f, -5.6f)),
    ];

    private static readonly RigPart[] s_sabatonFootFrontSide =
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
        ArmourStyle.Greaves => Pick(view, s_greavesLegFrontSideBack, s_greavesLegFrontSideBack, s_greavesLegFrontSideBack),
        ArmourStyle.Plate => Pick(view, s_plateLegFrontSideBack, s_plateLegFrontSideBack, s_plateLegFrontSideBack),
        ArmourStyle.Wrap or ArmourStyle.Cap or ArmourStyle.Hood or ArmourStyle.Greathelm or ArmourStyle.Crown or ArmourStyle.Circlet or
            ArmourStyle.Horned or ArmourStyle.Chitin or ArmourStyle.Tunic or ArmourStyle.Jerkin or ArmourStyle.Cuirass or
            ArmourStyle.Scale or ArmourStyle.Robe or ArmourStyle.Shoe or ArmourStyle.TallBoot or ArmourStyle.Sabaton or ArmourStyle.None or _ => Pick(view, s_wrapLegFrontSideBack, s_wrapLegFrontSideBack, s_wrapLegFrontSideBack),
    };

    internal static ReadOnlySpan<RigPart> Foot(ArmourStyle style, RigView view) => style switch
    {
        ArmourStyle.TallBoot => Pick(view, s_tallBootFootFrontSideBack, s_tallBootFootFrontSideBack, s_tallBootFootFrontSideBack),
        ArmourStyle.Sabaton => Pick(view, s_sabatonFootFrontSide, s_sabatonFootFrontSide, s_sabatonFootBack),
        ArmourStyle.Shoe or ArmourStyle.Cap or ArmourStyle.Hood or ArmourStyle.Greathelm or ArmourStyle.Crown or ArmourStyle.Circlet or
            ArmourStyle.Horned or ArmourStyle.Chitin or ArmourStyle.Tunic or ArmourStyle.Jerkin or ArmourStyle.Cuirass or
            ArmourStyle.Scale or ArmourStyle.Robe or ArmourStyle.Wrap or ArmourStyle.Greaves or ArmourStyle.Plate or ArmourStyle.None or _ => Pick(view, s_shoeFootFrontSide, s_shoeFootFrontSide, s_shoeFootBack),
    };

    private static RigPart[] Pick(RigView view, RigPart[] front, RigPart[] side, RigPart[] back) => view switch
    {
        RigView.Side => side,
        RigView.Back => back,
        RigView.Front => front,
        _ => front,
    };
}
