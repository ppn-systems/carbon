// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>A preview that stages its state in the first frame and leaves it there.</summary>
internal abstract class OncePreview : UiPreview
{
    private bool _shown;

    public override Vector2? Apply(in PreviewFrame frame)
    {
        if (!_shown)
        {
            _shown = this.TryShow();
        }

        return null;
    }

    /// <summary>Stages the state; returns <see langword="false"/> to be asked again next frame.</summary>
    protected abstract bool TryShow();
}
