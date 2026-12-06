// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carbon.Graphics.Audio.Catalog;

/// <summary>JSON shape of one cue in <c>audio.json</c>.</summary>
internal sealed class AudioCueDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("files")]
    public List<string> Files { get; set; } = [];

    [JsonPropertyName("bus")]
    public string Bus { get; set; } = "sfx";

    [JsonPropertyName("volume")]
    public float Volume { get; set; } = 1f;

    [JsonPropertyName("pitchMin")]
    public float PitchMin { get; set; } = 1f;

    [JsonPropertyName("pitchMax")]
    public float PitchMax { get; set; } = 1f;

    [JsonPropertyName("volumeJitter")]
    public float VolumeJitter { get; set; }

    [JsonPropertyName("maxInstances")]
    public int MaxInstances { get; set; } = 4;

    [JsonPropertyName("cooldownMs")]
    public int CooldownMs { get; set; }

    [JsonPropertyName("priority")]
    public int Priority { get; set; } = 50;

    [JsonPropertyName("loop")]
    public bool Loop { get; set; }

    [JsonPropertyName("spatial")]
    public bool Spatial { get; set; }

    [JsonPropertyName("maxDistance")]
    public float MaxDistance { get; set; } = 720f;

    [JsonPropertyName("duckDb")]
    public float DuckDb { get; set; }

    [JsonPropertyName("stream")]
    public bool Stream { get; set; }
}
