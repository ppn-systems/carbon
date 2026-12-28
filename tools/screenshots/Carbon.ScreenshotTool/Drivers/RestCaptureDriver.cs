// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// Holds a capture until whoever is meant to rest does (<c>CARBON_CAPTURE_REST=self|other|both</c>, ADR-206), lying still
/// in their bed or sitting.
/// </summary>
/// <param name="session">The world session.</param>
/// <param name="who">Who must rest; empty when the check is off.</param>
internal sealed class RestCaptureDriver(IWorldSession session, string who) : CaptureDriver
{
    private const int LastFrame = 1500;

    private bool _seen;

    /// <summary>Gets what was asked for and did not happen, or <see langword="null"/>.</summary>
    public override string? Failure => who.Length > 0 && !_seen ? $"nobody rests as asked ({who})" : null;

    public override bool IsCaptureWaiting(in CaptureFrame view)
    {
        if (who.Length == 0 || _seen)
        {
            return false;
        }

        _seen = (who == "other" || Rests(session.Needs.RestPicture)) && (who == "self" || this.SomeoneElseRests());
        if (_seen)
        {
            Console.WriteLine($"[Subject] {who} resting at frame {view.Frame}");
        }

        return !_seen && view.Frame < LastFrame;
    }

    private static bool Rests(in RestPicture rest) =>
        rest.Mode == RestMode.Sitting || (rest.Mode != RestMode.None && rest.Settle >= 1f);

    private bool SomeoneElseRests()
    {
        for (int i = 0; i < session.RemoteEntities.Count; i++)
        {
            if (Rests(session.RemoteEntities[i].Rest))
            {
                return true;
            }
        }

        return false;
    }
}
