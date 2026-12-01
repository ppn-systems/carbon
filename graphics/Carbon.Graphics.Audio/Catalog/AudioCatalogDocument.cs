// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carbon.Graphics.Audio.Catalog;

/// <summary>JSON shape of <c>audio.json</c> (camelCase).</summary>
internal sealed class AudioCatalogDocument
{
    [JsonPropertyName("cues")]
    public List<AudioCueDocument> Cues { get; set; } = [];
}
