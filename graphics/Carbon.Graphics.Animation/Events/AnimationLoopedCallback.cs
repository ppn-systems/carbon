// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Animation.Controllers;

namespace Carbon.Graphics.Animation.Events;

/// <summary>
/// Delegate invoked when a looping animation wraps from the end back to the start.
/// </summary>
/// <param name="animator">The animator triggering the event.</param>
public delegate void AnimationLoopedCallback(SpriteAnimator animator);
