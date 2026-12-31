// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells.Stage;

namespace Carbon.Desktop.Hud.ItemCells;

/// <summary>
/// The life of the moment of a hand-in: a window asks, the server's answer starts it only when it took the thing, and it
/// ends in its time. What was asked, and what an answer looks like, is the window's own.
/// </summary>
internal sealed class HandInMoment
{
    /// <summary>How long the handed-in thing stays.</summary>
    public const float Seconds = 1.2f;

    private const float Press = 1.3f;

    /// <summary>Gets whether an answer is waited for.</summary>
    public bool Asking { get; private set; }

    /// <summary>Gets whether the moment is on.</summary>
    public bool Running { get; private set; }

    /// <summary>Gets when the moment started, in the window's seconds.</summary>
    public float Since { get; private set; }

    /// <summary>What the mark of a hand-in pressed at <paramref name="since"/> looks like now.</summary>
    public static StageMoment Look(float since, float time, in ThingStageStyle style) =>
        StageMoment.At(since, Seconds, time, in style, Press);

    public void Ask() => this.Asking = true;

    /// <summary>Drops what was asked: something else was done instead.</summary>
    public void Forget() => this.Asking = false;

    /// <summary>Takes the server's answer; the moment starts when it <paramref name="took"/> what was asked.</summary>
    public void Answer(bool took, float time)
    {
        this.Asking = false;
        if (took)
        {
            this.Running = true;
            this.Since = time;
        }
    }

    /// <summary>Ends the moment when its time is over, once per frame.</summary>
    public void Follow(float time)
    {
        if (this.Running && !(time - this.Since < Seconds))
        {
            this.End();
        }
    }

    /// <summary>Ends the moment before its time.</summary>
    public void End() => this.Running = false;

    /// <summary>Forgets everything: the window is opened anew.</summary>
    public void Reset()
    {
        this.Forget();
        this.End();
    }
}
