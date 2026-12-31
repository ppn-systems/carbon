// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Audio.Voices;

namespace Carbon.Desktop.Audio.Playback;

/// <summary>
/// A started voice and the engine that started it, counted from 0. A replaced engine hands out the same slots again, so a
/// handle of an earlier one refers to nothing.
/// </summary>
internal readonly record struct SoundHandle(int Engine, AudioVoiceHandle Voice);
