// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// The shipped English text as the game has it. A test that counts a frame's bytes needs it: without a localizer every
/// derived key is concatenated anew.
/// </summary>
internal static class EnglishText
{
    public static Localizer Create()
    {
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));
        _ = localizer.SetLanguage("en");
        return localizer;
    }
}
