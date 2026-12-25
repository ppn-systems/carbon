// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>
/// Who has the attack press being held: the world keeps a press it struck with until it is let go, and every other press
/// is someone else's. It must hear of every frame, also of those in which the world takes no input.
/// </summary>
internal sealed class PressOwner
{
    /// <summary>Gets whether the press being held struck in the world, so it may strike again.</summary>
    public bool IsTheWorlds { get; private set; }

    /// <summary>Hears of one frame of the attack input; a new press and a let-go both end the last owner's claim.</summary>
    /// <param name="pressed">Whether a press began this frame.</param>
    /// <param name="down">Whether it is held.</param>
    public void Hear(bool pressed, bool down)
    {
        if (pressed || !down)
        {
            this.IsTheWorlds = false;
        }
    }

    /// <summary>Gives this frame's press to the world.</summary>
    public void TakeForTheWorld() => this.IsTheWorlds = true;
}
