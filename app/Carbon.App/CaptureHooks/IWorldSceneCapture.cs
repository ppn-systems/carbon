// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Feedback;
using Carbon.App.Input;
using Carbon.Graphics.Scenes.Abstractions;

namespace Carbon.App.CaptureHooks;

/// <summary>Per-frame world capture hook driving automated screenshot aids, subject framing, and window exit.</summary>
internal interface IWorldSceneCapture
{
    /// <summary>Optionally pins input fields such as cursor coordinates before routing.</summary>
    DesktopInputFrame PinInput(in DesktopInputFrame input);

    /// <summary>Advances automated capture drivers before the frame updates.</summary>
    void BeforeUpdate(int frame);

    /// <summary>Applies frame aids and returns an optional cursor override in canvas/screen space.</summary>
    Vector2? ApplyFrameAids(int windowWidth, int windowHeight, CombatFeedbackTracker feedback, int frame);

    /// <summary>Optionally pins what is seen of the dread of the underworld, so that a picture can show a sign.</summary>
    DreadView PinDread(DreadView seen, Vector2 hero, float tileSize) => seen;

    /// <summary>Optionally steers player movement toward the configured capture subject.</summary>
    Vector2 SteerMovement(Vector2 move, IReadOnlyList<RemoteEntityView> remotes, Vector2 playerPos);

    /// <summary>Runs after rendering to open capture modals, save frames, and auto-exit when complete.</summary>
    void AfterFrame(
        SceneContext context,
        int frame,
        bool otherInteractionsWaiting,
        IReadOnlyList<RemoteEntityView> remotes,
        WaterView water,
        Func<Vector2, Vector2> worldToScreen,
        bool playerDead);
}
