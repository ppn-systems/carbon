// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Graphics.Audio.Backend;

/// <summary>
/// Output device abstraction (ADR-057): fixed voice slots for decoded clips plus a few queued streams for music and
/// ambience. <see cref="AudioEngine"/> owns all mixing decisions; a backend only applies gain, pitch and pan.
/// </summary>
public interface IAudioBackend : IDisposable
{
    /// <summary>Gets a value indicating whether a real output device is open.</summary>
    bool IsAvailable { get; }

    /// <summary>Gets the opened device name (empty when none).</summary>
    string DeviceName { get; }

    /// <summary>Uploads a decoded clip.</summary>
    /// <param name="pcm">Interleaved signed 16-bit samples.</param>
    /// <param name="channels">1 or 2.</param>
    /// <param name="sampleRate">Sample rate in Hz.</param>
    /// <returns>Clip id, or <c>-1</c> when it could not be uploaded.</returns>
    int LoadClip(ReadOnlySpan<short> pcm, int channels, int sampleRate);

    /// <summary>Starts <paramref name="clip"/> on voice <paramref name="voice"/>, replacing whatever it played.</summary>
    /// <param name="voice">Voice slot.</param>
    /// <param name="clip">Clip id.</param>
    /// <param name="gain">Linear gain.</param>
    /// <param name="pitch">Pitch multiplier.</param>
    /// <param name="pan">Stereo pan <c>-1..1</c>.</param>
    /// <param name="looping">Whether to loop.</param>
    void PlayVoice(int voice, int clip, float gain, float pitch, float pan, bool looping);

    /// <summary>Updates gain and pan of a playing voice.</summary>
    /// <param name="voice">Voice slot.</param>
    /// <param name="gain">Linear gain.</param>
    /// <param name="pan">Stereo pan <c>-1..1</c>.</param>
    void UpdateVoice(int voice, float gain, float pan);

    /// <summary>Stops a voice.</summary>
    /// <param name="voice">Voice slot.</param>
    void StopVoice(int voice);

    /// <summary>Gets whether a voice is still sounding.</summary>
    /// <param name="voice">Voice slot.</param>
    /// <returns><see langword="true"/> while playing.</returns>
    bool IsVoicePlaying(int voice);

    /// <summary>Resets stream <paramref name="stream"/> for new PCM of the given format.</summary>
    /// <param name="stream">Stream slot.</param>
    /// <param name="channels">1 or 2.</param>
    /// <param name="sampleRate">Sample rate in Hz.</param>
    void StartStream(int stream, int channels, int sampleRate);

    /// <summary>Reclaims played buffers and returns how many chunks the stream can accept now.</summary>
    /// <param name="stream">Stream slot.</param>
    /// <returns>Free buffer count.</returns>
    int FreeStreamBuffers(int stream);

    /// <summary>Queues one chunk of interleaved PCM (and keeps the stream playing).</summary>
    /// <param name="stream">Stream slot.</param>
    /// <param name="pcm">Interleaved signed 16-bit samples.</param>
    void QueueStream(int stream, ReadOnlySpan<short> pcm);

    /// <summary>Sets a stream's linear gain.</summary>
    /// <param name="stream">Stream slot.</param>
    /// <param name="gain">Linear gain.</param>
    void SetStreamGain(int stream, float gain);

    /// <summary>Stops a stream and drops queued audio.</summary>
    /// <param name="stream">Stream slot.</param>
    void StopStream(int stream);
}
