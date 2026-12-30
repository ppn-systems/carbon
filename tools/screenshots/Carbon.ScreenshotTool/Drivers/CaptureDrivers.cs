// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Input;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>Asks a list of drivers as one.</summary>
/// <param name="drivers">The drivers, in the order they update and steer.</param>
internal sealed class CaptureDrivers(IReadOnlyList<CaptureDriver> drivers)
{
    /// <summary>Gets what the first driver that failed says, or <see langword="null"/>.</summary>
    public string? Failure
    {
        get
        {
            for (int i = 0; i < drivers.Count; i++)
            {
                if (drivers[i].Failure is { } reason)
                {
                    return reason;
                }
            }

            return null;
        }
    }

    /// <summary>Gets whether a driver says itself when the asked window is not up.</summary>
    public bool ReportsItsWindow
    {
        get
        {
            for (int i = 0; i < drivers.Count; i++)
            {
                if (drivers[i].ReportsItsWindow)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Gets why the shot is refused: what the scene check says, before what a driver says.</summary>
    public string? Refusal(string? scene) => scene ?? this.Failure;

    public void Update(int frame)
    {
        for (int i = 0; i < drivers.Count; i++)
        {
            drivers[i].Update(frame);
        }
    }

    public void AfterRender(in CaptureFrame view)
    {
        for (int i = 0; i < drivers.Count; i++)
        {
            drivers[i].AfterRender(view);
        }
    }

    /// <summary>Asks from the last driver up and stops at the first that waits.</summary>
    public bool IsCaptureWaiting(in CaptureFrame view)
    {
        for (int i = drivers.Count - 1; i >= 0; i--)
        {
            if (drivers[i].IsCaptureWaiting(view))
            {
                return true;
            }
        }

        return false;
    }

    public Vector2 Steer(Vector2 move, IReadOnlyList<RemoteEntityView> remotes, Vector2 player)
    {
        for (int i = 0; i < drivers.Count; i++)
        {
            move = drivers[i].Steer(move, remotes, player);
        }

        return move;
    }

    public DesktopInputFrame PinInput(DesktopInputFrame input)
    {
        for (int i = 0; i < drivers.Count; i++)
        {
            input = drivers[i].PinInput(in input);
        }

        return input;
    }

    public Vector2? Mouse(int frame, int width, int height)
    {
        for (int i = 0; i < drivers.Count; i++)
        {
            if (drivers[i].Mouse(frame, width, height) is { } pinned)
            {
                return pinned;
            }
        }

        return null;
    }
}
