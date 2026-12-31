// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.Overlays.Nameplates;

/// <summary>Keeps the plate strings of the actors seen, so nothing is formatted or measured again each frame.</summary>
internal sealed class NameplateTitleCache
{
    private const int MaxTitles = 512;

    private readonly Dictionary<ulong, NameplateTitle> _titles = new();

    public NameplateTitle Get(ulong id, in NameplateTitleKey key, BitmapFont nameFont, BitmapFont realmFont)
    {
        if (!_titles.TryGetValue(id, out NameplateTitle? title))
        {
            if (_titles.Count >= MaxTitles)
            {
                _titles.Clear();
            }

            title = new NameplateTitle();
            _titles.Add(id, title);
        }

        title.Refresh(in key, nameFont, realmFont);
        return title;
    }
}
