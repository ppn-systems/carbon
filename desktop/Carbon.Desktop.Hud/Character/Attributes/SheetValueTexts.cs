// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Character.Attributes;

/// <summary>
/// The values of the sheet as written, the previewed one where a point would change it; written again only when a number,
/// the rules or the language change.
/// </summary>
internal sealed class SheetValueTexts
{
    private readonly string[] _texts = new string[SheetValues.All.Length];
    private readonly bool[] _changed = new bool[SheetValues.All.Length];
    private (DerivedCharacterStats Now, DerivedCharacterStats Next, ProgressionConfig? Config, int Level, int Version) _key;

    /// <summary>Takes this frame's numbers; <see cref="CharacterStatsPreview.Config"/> must be set.</summary>
    public void Refresh(CharacterStatsPreview preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        ProgressionConfig config = preview.Config ?? throw new InvalidOperationException("The rules are not synced yet.");
        (DerivedCharacterStats, DerivedCharacterStats, ProgressionConfig?, int, int) key =
            (preview.Current, preview.Preview, config, preview.Level, GameText.Current.Version);
        if (key == _key)
        {
            return;
        }

        _key = key;
        SheetReading now = new(preview.Current, config, preview.Level);
        SheetReading next = new(preview.Preview, config, preview.Level);
        for (int i = 0; i < _texts.Length; i++)
        {
            SheetValue value = SheetValues.All[i];
            string current = value.Write(now);
            string after = preview.PreviewAttribute is null ? current : value.Write(next);
            _changed[i] = !string.Equals(current, after, StringComparison.Ordinal);
            _texts[i] = after;
        }
    }

    /// <summary>Gets the text of value <paramref name="index"/> and whether a point would change it.</summary>
    public string Get(int index, out bool changes)
    {
        changes = _changed[index];
        return _texts[index];
    }
}
