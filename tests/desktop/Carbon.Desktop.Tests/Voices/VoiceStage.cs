// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Tests.Fakes;

namespace Carbon.Desktop.Tests.Voices;

/// <summary>The shipped catalogue over an output that remembers what was started, for a voice heard on its own.</summary>
internal sealed class VoiceStage
{
    private readonly NamedAudio _sound = NamedAudio.Create();

    public GameAudio Audio => _sound.Audio;

    public NamedAudio Sound => _sound;

    /// <summary>Gets the files started since the last call, and forgets them; engine time moves past every cooldown.</summary>
    public string[] Heard()
    {
        string[] heard = [.. _sound.Started];
        _sound.Started.Clear();
        for (int i = 0; i < 40; i++)
        {
            _sound.Audio.Update(0.25f);
        }

        return heard;
    }
}
