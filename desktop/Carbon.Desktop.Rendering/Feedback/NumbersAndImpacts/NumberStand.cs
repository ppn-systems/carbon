// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;

/// <summary>Where a floating number's place stands towards the figure it is about.</summary>
internal enum NumberStand : byte
{
    /// <summary>Not yet looked for: the figure is asked at the first frame the number is drawn.</summary>
    Unplaced,

    /// <summary>At the point it was sent for: a word, or a figure that is gone.</summary>
    AsSent,

    /// <summary>At the edge of the figure, on the side it drifts to.</summary>
    Beside,

    /// <summary>Centred over the figure and its plate.</summary>
    Over,
}
