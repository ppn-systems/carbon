// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>
/// The three values of an element, written here and nowhere else. Neighbours in a fight differ in lightness as well as in
/// hue: frost is pale where water is deep, storm is pale where dark is deep.
/// </summary>
/// <param name="Rim">The dark edge.</param>
/// <param name="Middle">The body, which is also the colour of the element where one colour is asked for.</param>
/// <param name="Core">The bright heart.</param>
internal readonly record struct ElementInks(ColorRgba Rim, ColorRgba Middle, ColorRgba Core)
{
    /// <summary>Gets the values of <paramref name="element"/>.</summary>
    public static ElementInks Of(Element element) => element switch
    {
        Element.Fire => new(new(185, 28, 28), new(249, 115, 22), new(255, 243, 176)),
        Element.Frost => new(new(3, 105, 161), new(125, 211, 252), new(240, 249, 255)),
        Element.Storm => new(new(124, 58, 237), new(196, 181, 253), new(255, 255, 255)),
        Element.Venom => new(new(54, 83, 20), new(132, 204, 22), new(217, 249, 157)),
        Element.Dark => new(new(59, 7, 100), new(147, 51, 234), new(216, 180, 254)),
        Element.Arcane => new(new(12, 74, 110), new(56, 189, 248), new(224, 242, 254)),
        Element.Earth => new(new(92, 51, 16), new(186, 128, 66), new(244, 214, 162)),
        Element.Water => new(new(30, 58, 138), new(37, 99, 235), new(165, 205, 255)),
        Element.Life => new(new(22, 101, 52), new(74, 222, 128), new(220, 252, 231)),
        Element.Plain or _ => new(new(74, 62, 50), new(178, 150, 110), new(245, 245, 244)),
    };
}
