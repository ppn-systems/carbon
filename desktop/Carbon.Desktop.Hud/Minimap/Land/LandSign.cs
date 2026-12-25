// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>
/// One small sign in cells of a tile: <c>L</c> lit, <c>M</c> body, <c>D</c> shade, <c>W</c> snow, <c>.</c> ground. The light
/// comes from the upper left. The tones are factors on the ground under it, so a sign keeps the ground's hue.
/// </summary>
/// <param name="Rows">The shape, one string per tile row.</param>
/// <param name="Light">Factor of the lit cells.</param>
/// <param name="Body">Factor of the body cells.</param>
/// <param name="Shade">Factor of the shaded cells.</param>
internal sealed record LandSign(string[] Rows, float Light, float Body, float Shade)
{
    public int Width => this.Rows[0].Length;

    public int Height => this.Rows.Length;
}
