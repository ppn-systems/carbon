// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>What changes in the picture of the balloon from one moment to the next.</summary>
/// <param name="Lean">Cells the crown stands downwind of the skirt.</param>
/// <param name="Burning">Whether the burner burns, which lights the lower envelope from inside.</param>
/// <param name="Flutter">Which of the pennant's pictures shows.</param>
/// <param name="Night">Whether the lanterns are lit.</param>
internal readonly record struct BalloonPose(int Lean, bool Burning, int Flutter, bool Night);
