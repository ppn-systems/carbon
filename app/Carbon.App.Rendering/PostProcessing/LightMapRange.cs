// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Rendering.PostProcessing;

/// <summary>The one scale of the light map (ADR-041), shared by the quads that fill it and the shader that reads it.</summary>
internal static class LightMapRange
{
    /// <summary>The light a full channel of the map stands for. A channel clips there, by itself, so it is above the limit.</summary>
    public const float Held = 3f;

    /// <summary>The light a quad of full colour and full opacity adds.</summary>
    public const float OfAQuad = 2f;

    /// <summary>The light of the middle of one lamp at full strength: where the limit begins, over the ambient.</summary>
    public const float LampPeak = 1.4f;

    /// <summary>The most light the strongest channel of a pixel keeps; the other two come down with it.</summary>
    public const float Ceiling = 2f;
}
