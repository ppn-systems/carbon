// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Flight.Balloon;

/// <summary>What changes in the picture of the balloon from one moment to the next.</summary>
/// <param name="Lean">Cells the crown stands downwind of the skirt.</param>
/// <param name="Burning">Whether the burner burns, which lights the lower envelope from inside.</param>
/// <param name="Flutter">Which of the pennant's pictures shows.</param>
/// <param name="Night">Whether the lanterns are lit.</param>
/// <param name="Trail">Cells what hangs stands behind the swing; the ropes sag a cell the same way.</param>
/// <param name="Downwind">Which way the air streams, 1 to the right and -1 to the left: the pennant flies with it.</param>
internal readonly record struct BalloonPose(int Lean, bool Burning, int Flutter, bool Night, int Trail = 0, int Downwind = 1);
