// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>status-details:N</c>: the details panel of the N-th status (ADR-029).</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class StatusDetailsPreview(PreviewSeed seed) : StatusPreview(seed)
{
    protected override Vector2? OnIcon(int index, in PreviewFrame frame)
    {
        if (!this.Seed.Hud.Input.IsStatusEffectDetailsOpen)
        {
            this.Seed.Hud.Elements.StatusStrip.OpenDetails(this.Seed.Session.LocalStatusEffects[index].EffectId);
        }

        return null;
    }
}
