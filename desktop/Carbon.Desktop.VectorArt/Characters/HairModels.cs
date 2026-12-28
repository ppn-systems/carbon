// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// The point tables of the four hairstyles, in design units around the head centre (0, -26.8; radius 6.9): a layer
/// drawn behind the body and a layer drawn over the face, for each view.
/// </summary>
internal static class HairModels
{
    /// <summary>Number of hairstyles; the look's hair part picks one.</summary>
    internal const int Styles = 4;

    private static readonly RigPart[] s_cropFrontOver =
    [
        new(PartTone.Shade, false, false, (-5.8f, -29.8f), (5.8f, -29.8f), (5.8f, -28.4f), (-5.8f, -28.4f)),
        new(PartTone.Main, true, false, (-7.8f, -30.6f), (-6.8f, -33.4f), (-3.8f, -34.9f), (3.8f, -34.9f), (6.8f, -33.4f), (7.8f, -30.6f)),
        new(PartTone.Main, true, false, (-7.8f, -30.8f), (-5.6f, -30.8f), (-5.8f, -27.6f), (-6.8f, -26.6f), (-7.8f, -27.4f)),
        new(PartTone.Main, true, false, (7.8f, -27.4f), (6.8f, -26.6f), (5.8f, -27.6f), (5.6f, -30.8f), (7.8f, -30.8f)),
        new(PartTone.Main, false, false, (-7.8f, -31.2f), (-2.9f, -31.2f), (-4.3f, -29.4f), (-7.8f, -29.0f)),
        new(PartTone.Main, false, false, (-2.3f, -31.2f), (2.3f, -31.2f), (1.1f, -29.4f), (-1.1f, -29.4f)),
        new(PartTone.Main, false, false, (7.8f, -29.0f), (4.3f, -29.4f), (2.9f, -31.2f), (7.8f, -31.2f)),
        new(PartTone.Light, false, false, (-5.8f, -31.9f), (-3.9f, -33.6f), (-0.4f, -33.8f), (-0.8f, -32.5f), (-3.4f, -32.3f)),
    ];

    private static readonly RigPart[] s_cropSideOver =
    [
        new(PartTone.Shade, false, false, (0.0f, -29.8f), (6.4f, -29.8f), (6.4f, -28.4f), (0.0f, -28.4f)),
        new(PartTone.Main, true, false, (-7.8f, -30.6f), (-6.8f, -33.5f), (-3.4f, -35.0f), (2.8f, -34.8f), (6.6f, -33.0f), (7.6f, -30.6f)),
        new(PartTone.Main, true, false, (-7.8f, -31.0f), (-2.0f, -31.0f), (-2.6f, -26.0f), (-3.8f, -23.5f), (-6.2f, -23.8f), (-7.8f, -27.4f)),
        new(PartTone.Main, false, false, (-2.2f, -31.2f), (3.0f, -31.2f), (1.4f, -29.4f), (-1.0f, -29.4f)),
        new(PartTone.Main, false, false, (3.8f, -31.2f), (7.6f, -31.2f), (6.8f, -29.2f), (5.4f, -29.4f)),
        new(PartTone.Light, false, false, (-5.8f, -31.9f), (-3.9f, -33.6f), (-0.4f, -33.8f), (-0.8f, -32.5f), (-3.4f, -32.3f)),
    ];

    // Seen from behind: two ears, a nape that ends in three locks, shade down the side away from the light and the whorl of
    // the crown.
    private static readonly RigPart[] s_cropBackOver =
    [
        // Ears and the two outer locks: a shape of ink with the colour inside it costs half the vertices of an outline.
        new(PartTone.Dark, false, false, (-9.4f, -28.6f), (-6.0f, -28.0f), (-7.4f, -23.8f)),
        new(PartTone.Trim, false, false, (-8.4f, -27.6f), (-6.4f, -27.2f), (-7.4f, -25.0f)),
        new(PartTone.Dark, false, false, (6.0f, -28.0f), (9.4f, -28.6f), (7.4f, -23.8f)),
        new(PartTone.Trim, false, false, (6.4f, -27.2f), (8.4f, -27.6f), (7.4f, -25.0f)),
        new(PartTone.Dark, false, false, (-7.0f, -26.4f), (-0.8f, -23.8f), (-5.0f, -20.4f)),
        new(PartTone.Main, false, false, (-6.0f, -26.0f), (-2.0f, -24.4f), (-4.8f, -21.8f)),
        new(PartTone.Dark, false, false, (0.8f, -23.8f), (7.0f, -26.4f), (5.0f, -20.4f)),
        new(PartTone.Main, false, false, (2.0f, -24.4f), (6.0f, -26.0f), (4.8f, -21.8f)),
        new(PartTone.Main, true, false, (-7.8f, -30.6f), (-5.8f, -34.1f), (0.0f, -35.1f), (5.8f, -34.1f), (7.8f, -30.6f), (7.0f, -25.6f),
            (0.0f, -22.4f), (-7.0f, -25.6f)),
        new(PartTone.Second, false, false, (7.7f, -30.6f), (6.9f, -25.7f), (3.4f, -25.8f), (4.7f, -29.4f)),
        new(PartTone.Second, false, false, (6.9f, -25.7f), (0.4f, -22.8f), (3.4f, -25.8f)),
        new(PartTone.Second, false, false, (-1.2f, -33.0f), (0.2f, -33.0f), (1.8f, -28.0f), (0.6f, -27.8f)),
        new(PartTone.Second, false, false, (1.4f, -32.8f), (2.6f, -32.4f), (4.6f, -29.0f), (3.6f, -28.6f)),
        new(PartTone.Light, false, false, (-5.8f, -31.9f), (-3.9f, -33.6f), (-0.4f, -33.8f), (-0.8f, -32.5f), (-3.4f, -32.3f)),
    ];

    private static readonly RigPart[] s_spikyFrontOver =
    [
        new(PartTone.Shade, false, false, (-5.8f, -29.8f), (5.8f, -29.8f), (5.8f, -28.4f), (-5.8f, -28.4f)),
        new(PartTone.Main, true, false, (-7.8f, -30.6f), (-6.8f, -33.4f), (-3.8f, -34.9f), (3.8f, -34.9f), (6.8f, -33.4f), (7.8f, -30.6f)),
        new(PartTone.Main, true, false, (-7.4f, -31.6f), (-5.6f, -37.6f), (-2.2f, -33.6f)),
        new(PartTone.Main, true, false, (-3.2f, -33.8f), (0.6f, -38.8f), (3.0f, -34.0f)),
        new(PartTone.Main, true, false, (2.4f, -33.8f), (6.8f, -37.0f), (7.8f, -31.0f)),
        new(PartTone.Main, true, false, (-7.0f, -32.4f), (-9.8f, -31.4f), (-7.0f, -28.8f)),
        new(PartTone.Main, true, false, (7.0f, -28.8f), (9.8f, -31.4f), (7.0f, -32.4f)),
        new(PartTone.Main, false, false, (-7.8f, -31.2f), (-2.9f, -31.2f), (-4.3f, -29.4f), (-7.8f, -29.0f)),
        new(PartTone.Main, false, false, (-2.3f, -31.2f), (2.3f, -31.2f), (1.1f, -29.4f), (-1.1f, -29.4f)),
        new(PartTone.Main, false, false, (7.8f, -29.0f), (4.3f, -29.4f), (2.9f, -31.2f), (7.8f, -31.2f)),
        new(PartTone.Light, false, false, (-5.8f, -31.9f), (-3.9f, -33.6f), (-0.4f, -33.8f), (-0.8f, -32.5f), (-3.4f, -32.3f)),
    ];

    private static readonly RigPart[] s_spikySideOver =
    [
        new(PartTone.Shade, false, false, (0.0f, -29.8f), (6.4f, -29.8f), (6.4f, -28.4f), (0.0f, -28.4f)),
        new(PartTone.Main, true, false, (-7.8f, -30.6f), (-6.8f, -33.5f), (-3.4f, -35.0f), (2.8f, -34.8f), (6.6f, -33.0f), (7.6f, -30.6f)),
        new(PartTone.Main, true, false, (-7.8f, -31.0f), (-2.0f, -31.0f), (-2.6f, -26.0f), (-3.8f, -23.5f), (-6.2f, -23.8f), (-7.8f, -27.4f)),
        new(PartTone.Main, true, false, (-7.4f, -31.6f), (-5.6f, -37.6f), (-2.2f, -33.6f)),
        new(PartTone.Main, true, false, (-3.2f, -33.8f), (0.6f, -38.8f), (3.0f, -34.0f)),
        new(PartTone.Main, true, false, (2.4f, -33.8f), (6.8f, -37.0f), (7.8f, -31.0f)),
        new(PartTone.Main, true, false, (-6.4f, -33.8f), (-10.2f, -34.2f), (-7.2f, -30.2f)),
        new(PartTone.Main, true, false, (-7.2f, -30.6f), (-9.8f, -27.8f), (-6.0f, -26.6f)),
        new(PartTone.Main, false, false, (-2.2f, -31.2f), (3.0f, -31.2f), (1.4f, -29.4f), (-1.0f, -29.4f)),
        new(PartTone.Main, false, false, (3.8f, -31.2f), (7.6f, -31.2f), (6.8f, -29.2f), (5.4f, -29.4f)),
        new(PartTone.Light, false, false, (-5.8f, -31.9f), (-3.9f, -33.6f), (-0.4f, -33.8f), (-0.8f, -32.5f), (-3.4f, -32.3f)),
    ];

    private static readonly RigPart[] s_spikyBackOver =
    [
        // Ears and the two outer locks: a shape of ink with the colour inside it costs half the vertices of an outline.
        new(PartTone.Dark, false, false, (-9.4f, -28.6f), (-6.0f, -28.0f), (-7.4f, -23.8f)),
        new(PartTone.Trim, false, false, (-8.4f, -27.6f), (-6.4f, -27.2f), (-7.4f, -25.0f)),
        new(PartTone.Dark, false, false, (6.0f, -28.0f), (9.4f, -28.6f), (7.4f, -23.8f)),
        new(PartTone.Trim, false, false, (6.4f, -27.2f), (8.4f, -27.6f), (7.4f, -25.0f)),
        new(PartTone.Dark, false, false, (-7.0f, -26.4f), (-0.8f, -23.8f), (-5.0f, -20.4f)),
        new(PartTone.Main, false, false, (-6.0f, -26.0f), (-2.0f, -24.4f), (-4.8f, -21.8f)),
        new(PartTone.Dark, false, false, (0.8f, -23.8f), (7.0f, -26.4f), (5.0f, -20.4f)),
        new(PartTone.Main, false, false, (2.0f, -24.4f), (6.0f, -26.0f), (4.8f, -21.8f)),
        new(PartTone.Main, true, false, (-7.8f, -30.6f), (-5.8f, -34.1f), (0.0f, -35.1f), (5.8f, -34.1f), (7.8f, -30.6f), (7.0f, -25.6f),
            (0.0f, -22.4f), (-7.0f, -25.6f)),
        new(PartTone.Second, false, false, (7.7f, -30.6f), (6.9f, -25.7f), (3.4f, -25.8f), (4.7f, -29.4f)),
        new(PartTone.Second, false, false, (6.9f, -25.7f), (0.4f, -22.8f), (3.4f, -25.8f)),
        new(PartTone.Main, true, false, (-7.4f, -31.6f), (-5.6f, -37.6f), (-2.2f, -33.6f)),
        new(PartTone.Main, true, false, (-3.2f, -33.8f), (0.6f, -38.8f), (3.0f, -34.0f)),
        new(PartTone.Main, true, false, (2.4f, -33.8f), (6.8f, -37.0f), (7.8f, -31.0f)),
        new(PartTone.Main, true, false, (-7.0f, -32.4f), (-9.8f, -31.4f), (-7.0f, -28.8f)),
        new(PartTone.Main, true, false, (7.0f, -28.8f), (9.8f, -31.4f), (7.0f, -32.4f)),
        new(PartTone.Light, false, false, (-5.8f, -31.9f), (-3.9f, -33.6f), (-0.4f, -33.8f), (-0.8f, -32.5f), (-3.4f, -32.3f)),
    ];

    private static readonly RigPart[] s_longFrontBehind =
    [
        new(PartTone.Main, true, true, (-7.6f, -32.0f), (7.6f, -32.0f), (8.6f, -24.0f), (7.4f, -17.0f), (-7.4f, -17.0f), (-8.6f, -24.0f)),
    ];

    private static readonly RigPart[] s_longFrontOver =
    [
        new(PartTone.Shade, false, false, (-5.8f, -29.8f), (5.8f, -29.8f), (5.8f, -28.4f), (-5.8f, -28.4f)),
        new(PartTone.Main, true, false, (-7.8f, -30.6f), (-6.8f, -33.4f), (-3.8f, -34.9f), (3.8f, -34.9f), (6.8f, -33.4f), (7.8f, -30.6f)),
        new(PartTone.Main, true, false, (-8.2f, -30.6f), (-5.4f, -30.6f), (-5.4f, -23.6f), (-6.6f, -21.2f), (-8.4f, -23.6f)),
        new(PartTone.Main, true, false, (8.4f, -23.6f), (6.6f, -21.2f), (5.4f, -23.6f), (5.4f, -30.6f), (8.2f, -30.6f)),
        new(PartTone.Main, false, false, (-7.8f, -31.2f), (0.0f, -31.2f), (-3.6f, -29.2f), (-7.8f, -28.4f)),
        new(PartTone.Main, false, false, (7.8f, -28.4f), (3.6f, -29.2f), (0.0f, -31.2f), (7.8f, -31.2f)),
        new(PartTone.Light, false, false, (-5.8f, -31.9f), (-3.9f, -33.6f), (-0.4f, -33.8f), (-0.8f, -32.5f), (-3.4f, -32.3f)),
    ];

    private static readonly RigPart[] s_longSideOver =
    [
        new(PartTone.Shade, false, false, (0.0f, -29.8f), (6.4f, -29.8f), (6.4f, -28.4f), (0.0f, -28.4f)),
        new(PartTone.Main, true, false, (-8.2f, -30.0f), (-3.0f, -30.0f), (-3.0f, -20.0f), (-4.6f, -15.8f), (-7.2f, -16.2f), (-8.8f, -23.0f)),
        new(PartTone.Main, true, false, (-8.0f, -31.0f), (-0.4f, -31.0f), (-0.4f, -24.6f), (-2.6f, -22.4f), (-8.0f, -23.0f)),
        new(PartTone.Main, true, false, (-7.8f, -30.6f), (-6.8f, -33.5f), (-3.4f, -35.0f), (2.8f, -34.8f), (6.6f, -33.0f), (7.6f, -30.6f)),
        new(PartTone.Main, false, false, (1.6f, -31.2f), (7.6f, -31.2f), (7.2f, -28.8f), (4.6f, -29.6f)),
        new(PartTone.Light, false, false, (-5.8f, -31.9f), (-3.9f, -33.6f), (-0.4f, -33.8f), (-0.8f, -32.5f), (-3.4f, -32.3f)),
    ];

    private static readonly RigPart[] s_longBackOver =
    [
        new(PartTone.Main, true, false, (-7.8f, -30.6f), (-6.8f, -33.4f), (-3.8f, -34.9f), (3.8f, -34.9f), (6.8f, -33.4f), (7.8f, -30.6f)),
        new(PartTone.Main, true, false, (-8.4f, -22.4f), (-3.0f, -22.4f), (-5.4f, -15.0f), (-7.2f, -17.4f)),
        new(PartTone.Main, true, false, (3.0f, -22.4f), (8.4f, -22.4f), (7.2f, -17.4f), (5.4f, -15.6f)),
        new(PartTone.Main, true, false, (-4.4f, -22.4f), (4.4f, -22.4f), (2.0f, -16.6f), (0.2f, -13.8f), (-1.8f, -16.6f)),
        new(PartTone.Main, true, true, (-7.8f, -30.8f), (7.8f, -30.8f), (8.6f, -23.0f), (7.6f, -19.6f), (-7.6f, -19.6f), (-8.6f, -23.0f)),
        new(PartTone.Light, false, false, (-5.8f, -31.9f), (-3.9f, -33.6f), (-0.4f, -33.8f), (-0.8f, -32.5f), (-3.4f, -32.3f)),
        new(PartTone.Second, false, false, (-3.4f, -28.6f), (-2.2f, -28.6f), (-2.8f, -18.2f), (-4.0f, -18.2f)),
        new(PartTone.Second, false, false, (2.4f, -27.0f), (3.6f, -27.0f), (4.6f, -18.2f), (3.4f, -18.2f)),
    ];

    private static readonly RigPart[] s_bobFrontBehind =
    [
        new(PartTone.Main, true, false, (-8.2f, -29.0f), (8.2f, -29.0f), (7.0f, -21.8f), (-7.0f, -21.8f)),
    ];

    private static readonly RigPart[] s_bobFrontOver =
    [
        new(PartTone.Shade, false, false, (-5.8f, -29.8f), (5.8f, -29.8f), (5.8f, -28.4f), (-5.8f, -28.4f)),
        new(PartTone.Main, true, false, (-8.4f, -30.2f), (-7.2f, -33.8f), (-3.8f, -35.4f), (3.8f, -35.4f), (7.2f, -33.8f), (8.4f, -30.2f)),
        new(PartTone.Main, true, false, (-8.6f, -30.4f), (-5.2f, -30.4f), (-5.4f, -24.4f), (-6.6f, -22.0f), (-8.8f, -25.4f)),
        new(PartTone.Main, true, false, (8.8f, -25.4f), (6.6f, -22.0f), (5.4f, -24.4f), (5.2f, -30.4f), (8.6f, -30.4f)),
        new(PartTone.Main, true, false, (-7.6f, -23.8f), (-4.0f, -23.2f), (-6.6f, -21.4f)),
        new(PartTone.Main, true, false, (6.6f, -21.4f), (4.0f, -23.2f), (7.6f, -23.8f)),
        new(PartTone.Main, false, false, (-5.4f, -31.4f), (7.8f, -31.4f), (6.4f, -27.6f), (2.4f, -28.6f), (-1.6f, -30.4f)),
        new(PartTone.Light, false, false, (-5.8f, -32.3f), (-3.9f, -34.0f), (-0.4f, -34.2f), (-0.8f, -32.9f), (-3.4f, -32.7f)),
    ];

    private static readonly RigPart[] s_bobSideOver =
    [
        new(PartTone.Shade, false, false, (0.0f, -29.8f), (6.4f, -29.8f), (6.4f, -28.4f), (0.0f, -28.4f)),
        new(PartTone.Main, true, false, (-8.6f, -31.0f), (-0.4f, -31.0f), (-0.4f, -24.4f), (-2.6f, -22.0f), (-6.6f, -21.8f), (-8.8f, -25.6f)),
        new(PartTone.Main, true, false, (-8.4f, -30.2f), (-7.2f, -33.8f), (-3.8f, -35.4f), (3.8f, -35.4f), (7.2f, -33.8f), (8.4f, -30.2f)),
        new(PartTone.Main, true, false, (-7.6f, -23.8f), (-4.0f, -23.2f), (-6.6f, -21.4f)),
        new(PartTone.Main, false, false, (-2.0f, -33.2f), (6.4f, -32.4f), (7.6f, -28.0f), (3.4f, -29.6f), (-2.0f, -30.2f)),
        new(PartTone.Light, false, false, (-5.8f, -32.3f), (-3.9f, -34.0f), (-0.4f, -34.2f), (-0.8f, -32.9f), (-3.4f, -32.7f)),
    ];

    private static readonly RigPart[] s_bobBackOver =
    [
        new(PartTone.Main, true, false, (-8.4f, -30.2f), (-7.2f, -33.8f), (-3.8f, -35.4f), (3.8f, -35.4f), (7.2f, -33.8f), (8.4f, -30.2f)),
        new(PartTone.Main, true, true, (-8.6f, -30.6f), (8.6f, -30.6f), (9.2f, -26.0f), (8.0f, -22.8f), (-8.0f, -22.8f), (-9.2f, -26.0f)),
        new(PartTone.Main, true, false, (-8.4f, -23.6f), (-0.2f, -23.6f), (-1.6f, -21.2f), (-5.8f, -21.0f)),
        new(PartTone.Main, true, false, (0.2f, -23.6f), (8.4f, -23.6f), (5.8f, -21.0f), (1.6f, -21.2f)),
        new(PartTone.Light, false, false, (-5.8f, -32.3f), (-3.9f, -34.0f), (-0.4f, -34.2f), (-0.8f, -32.9f), (-3.4f, -32.7f)),
        new(PartTone.Second, false, false, (-0.6f, -28.6f), (0.6f, -28.6f), (0.2f, -23.0f), (-1.0f, -23.0f)),
    ];

    private static readonly RigPart[][] s_behind =
    [
        [], [], [],
        [], [], [],
        s_longFrontBehind, [], [],
        s_bobFrontBehind, [], [],
    ];

    private static readonly RigPart[][] s_over =
    [
        s_cropFrontOver, s_cropSideOver, s_cropBackOver,
        s_spikyFrontOver, s_spikySideOver, s_spikyBackOver,
        s_longFrontOver, s_longSideOver, s_longBackOver,
        s_bobFrontOver, s_bobSideOver, s_bobBackOver,
    ];

    internal static ReadOnlySpan<RigPart> Behind(int style, RigView view) => s_behind[Index(style, view)];

    internal static ReadOnlySpan<RigPart> Over(int style, RigView view) => s_over[Index(style, view)];

    private static int Index(int style, RigView view) => (Math.Clamp(style, 0, Styles - 1) * 3) + (int)view;
}
