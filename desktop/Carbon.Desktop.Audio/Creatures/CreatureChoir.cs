// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Audio.Playback;

namespace Carbon.Desktop.Audio.Creatures;

/// <summary>
/// Holds a kind of voices in the world to a few at once, so that the nearest keep theirs: the creatures to
/// <see cref="MaxVoices"/>, the passers to their own number. Allocation-free.
/// </summary>
internal sealed class CreatureChoir(GameAudio audio, int voices = CreatureChoir.MaxVoices)
{
    /// <summary>Most creature voices at once.</summary>
    public const int MaxVoices = 6;

    private readonly SoundHandle[] _handles = new SoundHandle[voices];
    private readonly Vector2[] _positions = new Vector2[voices];

    /// <summary>
    /// Starts <paramref name="cue"/> when a voice is silent, or in place of the farthest one when the newcomer is nearer
    /// than it. Returns <see langword="false"/> when there is no room.
    /// </summary>
    public bool TryStart(string cue, Vector2 position, out SoundHandle handle)
    {
        int free = this.FreeVoice(position);
        handle = default;
        if (free < 0)
        {
            return false;
        }

        handle = audio.Start(cue, position);
        _handles[free] = handle;
        _positions[free] = position;
        return true;
    }

    private int FreeVoice(Vector2 position)
    {
        Vector2 listener = audio.Engine.ListenerPosition;
        int farthest = -1;
        float distance = Vector2.DistanceSquared(position, listener);
        for (int i = 0; i < _handles.Length; i++)
        {
            if (!audio.IsPlaying(_handles[i]))
            {
                return i;
            }

            float other = Vector2.DistanceSquared(_positions[i], listener);
            if (other > distance)
            {
                farthest = i;
                distance = other;
            }
        }

        if (farthest >= 0)
        {
            audio.Stop(_handles[farthest]);
        }

        return farthest;
    }
}
