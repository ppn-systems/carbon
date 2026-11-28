// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Animation.Controllers;

namespace Carbon.Graphics.Animation.Events;

/// <summary>
/// Delegate invoked when a non-looping animation reaches its completion.
/// </summary>
/// <param name="animator">The animator triggering the event.</param>
public delegate void AnimationCompletedCallback(SpriteAnimator animator);
