// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.Numerics;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>focus:N</c> presses Tab N times in the window the scenario opened, so what follows the keyboard can be reviewed.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class FocusPreview(PreviewSeed seed) : UiPreview
{
    public override Vector2? Apply(in PreviewFrame frame)
    {
        if (seed.Hud.Input.FocusedRect is null && int.TryParse(seed.Argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out int presses))
        {
            for (int i = 0; i < presses; i++)
            {
                seed.Hud.Input.MoveFocus(seed.Session.Death, backwards: false, frame.Width, frame.Height);
            }
        }

        return null;
    }
}
