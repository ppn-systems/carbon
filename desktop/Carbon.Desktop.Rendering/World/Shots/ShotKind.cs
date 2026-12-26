// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Effects;

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>One row of the table of shots: what flies under a number, and its two pictures.</summary>
internal sealed class ShotKind
{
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
        bool monsters = ShotSide.IsMonsters(number);
        this.First = new ShotSprite(drawing, monsters, size == ShotSize.Heavy);
        this.Second = ReferenceEquals(drawing, second) ? this.First : new ShotSprite(second, monsters, size == ShotSize.Heavy);
    }

    /// <summary>Gets the number the packets carry.</summary>
    public ushort Number { get; }

    public ShotForm Form { get; }

    public Element Element { get; }

    public ShotSize Size { get; }

    /// <summary>Gets the picture it holds when nothing may move.</summary>
    public ShotSprite First { get; }

    /// <summary>Gets the other picture: a flicker, or for a pulse the smaller core.</summary>
    public ShotSprite Second { get; }

    /// <summary>Gets whether the two pictures are a pulse of light, which Reduce Flashes holds as well.</summary>
    public bool Pulses => this.Form == ShotForm.Orb && this.Element is Element.Arcane or Element.Dark;
}
