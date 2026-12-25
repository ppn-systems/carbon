// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// The shipped English text as the game has it, until disposed. A test that counts a frame's bytes needs it: without a
/// localizer every derived key is concatenated anew.
/// </summary>
internal sealed class EnglishText : IDisposable
{
    private readonly ILocalizer _previous = GameText.Current;

    public EnglishText()
    {
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));
        _ = localizer.SetLanguage("en");
        GameText.Current = localizer;
    }

    public void Dispose() => GameText.Current = _previous;
}
