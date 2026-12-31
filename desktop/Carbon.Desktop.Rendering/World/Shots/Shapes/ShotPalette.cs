// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Effects;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Shots.Shapes;

/// <summary>The colour of each ink of a shot: the element's three, and what every shot shares.</summary>
internal static class ShotPalette
{
    /// <summary>The dark outline of every shot.</summary>
    public static readonly ColorRgba Outline = new(22, 16, 30);

    /// <summary>The leading edge of a monster's shot.</summary>
    public static readonly ColorRgba Edge = new(255, 56, 70);

    /// <summary>The wood of a plain shaft.</summary>
    public static readonly ColorRgba Wood = new(180, 100, 40);

    /// <summary>The steel of a plain head.</summary>
    public static readonly ColorRgba Steel = new(154, 168, 188);

    private static readonly ColorRgba s_strand = new(241, 241, 236);
    private static readonly ColorRgba s_glint = new(226, 232, 240);

    // Tan, never red: red at the edge of a shot means that it is a monster's.
    private static readonly ColorRgba s_fletch = new(201, 164, 106);
    private static readonly ColorRgba s_bone = new(240, 230, 205);

    /// <summary>Gets the colour of <paramref name="ink"/> on a shot of <paramref name="element"/>.</summary>
    public static ColorRgba Of(ShotInk ink, Element element)
    {
        ElementInks inks = ElementInks.Of(element);
        return ink switch
        {
            ShotInk.Edge => Edge,
            ShotInk.Outline => Outline,
            ShotInk.Rim => inks.Rim,
            ShotInk.Middle => inks.Middle,
            ShotInk.Core => inks.Core,
            ShotInk.Wood => Wood,
            // The head and the feathers of an arrow of an element carry it; a plain one is steel and tan goose.
            ShotInk.Head => element == Element.Plain ? Steel : inks.Middle,
            ShotInk.Glint => element == Element.Plain ? s_glint : inks.Core,
            ShotInk.Pale => element == Element.Plain ? s_strand : inks.Core,
            ShotInk.Fletch => element == Element.Plain ? s_fletch : inks.Core,
            ShotInk.Bone or _ => s_bone,
        };
    }
}
