// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// An amount written as exactly as its room allows: whole with grouped digits while that fits, else compact (ADR-188).
/// The room is measured with the font it is drawn in; the text is made again only when the amount, the room, the font or
/// the language changes.
/// </summary>
internal sealed class FittedAmount
{
    private readonly CachedLabel<Key> _text = new();
    private readonly Func<Key, string> _write;
    private readonly string _key;
    private readonly string _name;

    /// <summary>Initializes the rule for the locale line <paramref name="key"/> with the placeholder <paramref name="name"/>.</summary>
    public FittedAmount(string key, string name)
    {
        _key = key;
        _name = name;
        _write = this.Write;
    }

    /// <summary>Gets the line for <paramref name="value"/> in <paramref name="room"/> units at <paramref name="scale"/>.</summary>
    public string Get(ulong value, float room, BitmapFont font, float scale)
    {
        ArgumentNullException.ThrowIfNull(font);
        return _text.Get(new Key(value, room, font, scale, GameText.Current.Version), _write);
    }

    private string Write(Key k)
    {
        string exact = GameText.Format(_key, new TextArg(_name, GameText.Numbers.Quantity(k.Value)));
        return k.Font.MeasureString(exact, scale: k.Scale).Width <= k.Room ? exact : GameText.Format(_key, TextArg.Compact(_name, k.Value));
    }

    private readonly record struct Key(ulong Value, float Room, BitmapFont Font, float Scale, int Version);
}
