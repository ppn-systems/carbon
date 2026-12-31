// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Desktop.Rendering.Effects.Sheets;

/// <summary>One repacked spritesheet entry inside <c>vfx.json</c>.</summary>
internal sealed class VfxClipEntry
{
    [JsonPropertyName("id")]
    public byte Id { get; set; }

    [JsonPropertyName("code")]
    public string Code { get; set; } = string.Empty;

    [JsonPropertyName("sheet")]
    public string Sheet { get; set; } = string.Empty;

    [JsonPropertyName("frameWidth")]
    public int FrameWidth { get; set; }

    [JsonPropertyName("frameHeight")]
    public int FrameHeight { get; set; }

    [JsonPropertyName("frameCount")]
    public int FrameCount { get; set; }

    [JsonPropertyName("columns")]
    public int Columns { get; set; }

    [JsonPropertyName("fps")]
    public int Fps { get; set; } = 15;

    [JsonPropertyName("additive")]
    public bool Additive { get; set; }

    [JsonPropertyName("anchorY")]
    public float AnchorY { get; set; } = 0.5f;

    [JsonPropertyName("upright")]
    public bool Upright { get; set; }

    [JsonPropertyName("defaultScale")]
    public float DefaultScale { get; set; } = 1.0f;
}
