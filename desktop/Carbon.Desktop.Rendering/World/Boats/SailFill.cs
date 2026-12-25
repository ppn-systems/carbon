// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>Which of its three pictures a sail shows: slack, half full or a full belly.</summary>
internal static class SailFill
{
    public const float Slack = 0f;
    public const float Half = 0.5f;
    public const float Full = 1f;

    /// <summary>Gets the picture of a boat under way by <paramref name="underway"/> (0 to 1) in a gust of 0 to 1.</summary>
    public static float Of(float underway, float gust)
    {
        float draw = underway * (0.65f + (0.7f * gust));
        return draw < 0.2f ? Slack : draw < 0.75f ? Half : Full;
    }
}
