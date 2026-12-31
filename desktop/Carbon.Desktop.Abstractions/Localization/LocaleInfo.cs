// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Localization.Text;

namespace Carbon.Desktop.Abstractions.Localization;

/// <summary>One selectable locale in <see cref="LocaleManifest"/>.</summary>
public sealed class LocaleInfo
{
    /// <summary>Gets or sets the locale code (also the <c>&lt;code&gt;.ini</c> file name).</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets the language name written in that language (e.g. <c>Tiếng Việt</c>).</summary>
    public string NativeName { get; set; } = string.Empty;

    /// <summary>Gets or sets how this language writes numbers (the <c>group</c> and <c>decimal</c> marks, ADR-141).</summary>
    public NumberText Numbers { get; set; } = NumberText.English;

    /// <summary>Gets or sets how this language writes a day (the <c>date</c> format, ADR-141).</summary>
    public string DateFormat { get; set; } = "yyyy-MM-dd";

    /// <summary>Gets or sets the ordered UI font stack (primary first) under <c>resources/fonts</c>.</summary>
    public List<LocaleFontFace> Fonts { get; set; } = [];

    /// <summary>Gets or sets the ordered title font stack (regions, bosses, quest items).</summary>
    public List<LocaleFontFace> DisplayFonts { get; set; } = [];

    /// <summary>Gets or sets the ordered arcane font stack (magic, relics/artifacts, dungeons).</summary>
    public List<LocaleFontFace> ArcaneFonts { get; set; } = [];

    /// <summary>Gets or sets the ordered numeric/combat font stack (damage numbers, combat log, status, stats).</summary>
    public List<LocaleFontFace> NumericFonts { get; set; } = [];
}
