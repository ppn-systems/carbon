// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.App.Hud.Reveal;

/// <summary>
/// The sounds that follow the picture: what happened between the last step of the show and this one. The client turns the
/// cues into audio; nothing here plays.
/// </summary>
internal static class RevealSounds
{
    /// <summary>The rarity from which a thing's stop rings out.</summary>
    public const byte RareFrom = 2;

    /// <summary>The cues of the step <paramref name="show"/> has just taken.</summary>
    public static RevealCue Of(RevealShow show)
    {
        ArgumentNullException.ThrowIfNull(show);
        if (show.Content is not { } content || show.IsLeaving)
        {
            return RevealCue.None;
        }

        RevealTimeline timeline = show.Timeline;
        float from = show.Previous;
        float to = show.Elapsed;
        RevealCue cues = RevealCue.None;
        // A press that jumped to the end is heard as the stop alone.
        if (!timeline.Still && !show.Skipped)
        {
            for (int i = 0; i < RevealTimeline.Shakes; i++)
            {
                cues |= Passed(from, to, RevealTimeline.ShakeStart(i)) ? RevealCue.Shake : RevealCue.None;
            }

            cues |= Passed(from, to, RevealTimeline.BurstAt) ? RevealCue.Burst : RevealCue.None;

            // One reel ticks for all, the first still running: more would be noise.
            for (int reel = 0; reel < timeline.Count; reel++)
            {
                if (to < timeline.StopAt(reel))
                {
                    cues |= (int)timeline.ReelPosition(reel, to) != (int)timeline.ReelPosition(reel, from) ? RevealCue.Tick : RevealCue.None;
                    break;
                }
            }
        }

        for (int reel = 0; reel < timeline.Count; reel++)
        {
            if (Passed(from, to, timeline.StopAt(reel)))
            {
                cues |= content.RarityAt(reel) >= RareFrom ? RevealCue.RareStop : RevealCue.Stop;
            }
        }

        return cues;
    }

    // From the last step, excluded, to this one: a time of zero is passed by the first step, whose last was before it.
    private static bool Passed(float from, float to, float at) => from < at && to >= at;
}
