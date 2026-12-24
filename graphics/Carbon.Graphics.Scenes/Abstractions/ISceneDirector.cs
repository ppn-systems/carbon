// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Scenes.Transitions;

namespace Carbon.Graphics.Scenes.Abstractions;

/// <summary>
/// Defines the state machine contract for orchestrating scene stack transitions, lifecycle dispatches, and modal scene nesting.
/// </summary>
public interface ISceneDirector : IDisposable
{
    /// <summary>
    /// Initiates a full scene change transition to an existing scene instance.
    /// </summary>
    /// <param name="nextScene">The scene to mount as active.</param>
    /// <param name="data">Optional payload data transferred into the next scene.</param>
    /// <param name="transitionDuration">Duration in seconds for fade transitions (0.0 for immediate swap).</param>
    void ChangeScene(IScene nextScene, SceneTransitionPayload? data = null, float transitionDuration = 0f);
}
