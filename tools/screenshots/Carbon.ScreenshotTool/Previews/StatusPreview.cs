// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.Numerics;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>status-hover:N</c>: the pointer on the N-th status icon (ADR-029).</summary>
/// <param name="seed">What the preview is made from.</param>
internal class StatusPreview(PreviewSeed seed) : UiPreview
{
    protected PreviewSeed Seed => seed;

    public sealed override string? Failure => this.TryIcon(out _)
        ? null
        : $"'{seed.Name}' names no status icon ({seed.Session.LocalStatusEffects.Count.ToString(CultureInfo.InvariantCulture)} shown)";

    public sealed override Vector2? Apply(in PreviewFrame frame) => this.TryIcon(out int index) ? this.OnIcon(index, frame) : null;

    /// <summary>Acts on the icon the scenario names.</summary>
    protected virtual Vector2? OnIcon(int index, in PreviewFrame frame) => seed.Hud.Elements.StatusStrip.IconCenter(index, frame.Width);

    protected bool TryIcon(out int index) =>
        int.TryParse(seed.Argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out index) &&
        index >= 0 && index < seed.Session.LocalStatusEffects.Count;
}
