// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.VectorArt.Characters;

/// <summary>Primitive kind of one <see cref="EyeShape"/>.</summary>
internal enum EyeShapeKind : byte
{
    /// <summary>Filled rectangle: <see cref="EyeShape.A"/> is the top-left corner, <see cref="EyeShape.B"/> the size.</summary>
    Rect,

    /// <summary>Filled circle: <see cref="EyeShape.A"/> is the centre, <see cref="EyeShape.Size"/> the radius.</summary>
    Circle,

    /// <summary>Line from <see cref="EyeShape.A"/> to <see cref="EyeShape.B"/>, <see cref="EyeShape.Size"/> thick.</summary>
    Line,
}
