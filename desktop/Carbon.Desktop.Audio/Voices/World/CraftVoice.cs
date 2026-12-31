// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Audio.Tracking;

namespace Carbon.Desktop.Audio.Voices.World;

/// <summary>A craft that is done, and each further piece the open furnace gives.</summary>
internal sealed class CraftVoice(GameAudio audio)
{
    private const float SecondsBetweenPieces = 1f;

    private float _quiet;

    /// <summary>Plays what this frame brings.</summary>
    public void Update(in MadeGoods now, in MadeGoods before, float dt)
    {
        _quiet -= dt;
        if (now.CraftsDone != before.CraftsDone)
        {
            audio.Play(AudioCueIds.CraftDone);
        }

        if (now.Furnace is { } furnace && before.Furnace is { } earlier && furnace.TileX == earlier.TileX && furnace.TileY == earlier.TileY &&
            furnace.Count > earlier.Count && _quiet <= 0f)
        {
            audio.Play(AudioCueIds.SmeltDone);
            _quiet = SecondsBetweenPieces;
        }
    }
}
