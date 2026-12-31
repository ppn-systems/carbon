// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Common;

/// <summary>How wide a person is drawn and where their feet are, and the box that makes of a height.</summary>
internal static class FigureBox
{
    /// <summary>World units from a character's position down to their feet.</summary>
    public const float FootOffset = 7f;

    /// <summary>Half the width of a person's body with arms and cape, in world units.</summary>
    public const float HalfWidth = 11f;

    /// <summary>The height a person is taken to be where their own art is not asked.</summary>
    public const float PersonHeight = 45f;

    /// <summary>Gets the box of a person at <paramref name="position"/>, from the feet up to <paramref name="height"/>.</summary>
    public static RectangleF BoxAt(Vector2 position, float height) =>
        new(position.X - HalfWidth, position.Y + FootOffset - height, HalfWidth * 2f, height);
}
