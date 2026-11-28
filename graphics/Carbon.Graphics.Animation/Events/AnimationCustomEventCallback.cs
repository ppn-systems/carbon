// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Animation.Controllers;

namespace Carbon.Graphics.Animation.Events;

/// <summary>
/// Delegate invoked when an animation frame with an attached event tag becomes active.
/// </summary>
/// <param name="animator">The animator triggering the event.</param>
/// <param name="eventTag">The event tag attached to the frame.</param>
public delegate void AnimationCustomEventCallback(SpriteAnimator animator, string eventTag);
