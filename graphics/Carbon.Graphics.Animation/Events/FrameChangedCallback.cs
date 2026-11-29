// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Animation.Controllers;

namespace Carbon.Graphics.Animation.Events;

/// <summary>
/// Delegate invoked when the active animation frame index changes during playback.
/// </summary>
/// <param name="animator">The animator triggering the event.</param>
/// <param name="frameIndex">The newly activated frame index.</param>
public delegate void FrameChangedCallback(SpriteAnimator animator, int frameIndex);
