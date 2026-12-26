// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>One line of the preview list.</summary>
/// <param name="Name">The value of <c>CARBON_UI_PREVIEW</c>; one that ends with a colon takes an argument after it.</param>
/// <param name="Create">Makes the preview.</param>
internal sealed record PreviewEntry(string Name, Func<PreviewSeed, UiPreview> Create)
{
    /// <summary>Gets whether <paramref name="value"/> names this entry.</summary>
    public bool Names(string value) =>
        this.Name.EndsWith(':') ? value.StartsWith(this.Name, StringComparison.Ordinal) : string.Equals(value, this.Name, StringComparison.Ordinal);
}
