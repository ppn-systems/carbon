// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Effects;

namespace Carbon.Desktop.Rendering.World.Shots.Shapes;

/// <summary>One row of the table of shots: what flies under a number, and its two pictures.</summary>
internal sealed class ShotKind
{
    private readonly (ShotSprite First, ShotSprite Second) _friendly;
    private readonly (ShotSprite First, ShotSprite Second) _hostile;

    /// <summary>Describes a shot that holds one picture.</summary>
    public ShotKind(ushort number, ShotForm form, Element element, ShotSize size, ShotDrawing drawing)
        : this(number, form, element, size, drawing, drawing)
    {
    }

    /// <summary>Describes a shot that moves between two pictures.</summary>
    public ShotKind(ushort number, ShotForm form, Element element, ShotSize size, ShotDrawing drawing, ShotDrawing second)
    {
        this.Number = number;
        this.Form = form;
        this.Element = element;
        this.Size = size;
        _friendly = Pair(drawing, second, hostile: false, size == ShotSize.Heavy);
        _hostile = Pair(drawing, second, hostile: true, size == ShotSize.Heavy);
    }

    /// <summary>Gets the number the packets carry.</summary>
    public ushort Number { get; }

    public ShotForm Form { get; }

    public Element Element { get; }

    public ShotSize Size { get; }

    /// <summary>
    /// Gets a picture of it, edged when it is hostile to whoever looks: the one it holds when nothing may move, or as
    /// <paramref name="second"/> the other, a flicker or for a pulse the smaller core.
    /// </summary>
    public ShotSprite Picture(bool second, bool hostile)
    {
        (ShotSprite first, ShotSprite other) = hostile ? _hostile : _friendly;
        return second ? other : first;
    }

    private static (ShotSprite First, ShotSprite Second) Pair(ShotDrawing drawing, ShotDrawing second, bool hostile, bool heavy)
    {
        ShotSprite first = new(drawing, hostile, heavy);
        return (first, ReferenceEquals(drawing, second) ? first : new ShotSprite(second, hostile, heavy));
    }
}
