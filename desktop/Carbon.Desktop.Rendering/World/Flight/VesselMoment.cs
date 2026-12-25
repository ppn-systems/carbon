// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>Where the balloon stands and how it hangs at one moment.</summary>
/// <param name="Height">Its middle as a share of the window height from the top.</param>
/// <param name="Dip">Cells it stands lower: the sink before a climb and the settle of the arrival.</param>
/// <param name="Sway">Cells it has swung to the side, as one body.</param>
/// <param name="Lean">Cells the envelope leans.</param>
/// <param name="Trail">Cells what hangs from the basket stands behind the swing.</param>
internal readonly record struct VesselMoment(float Height, int Dip, int Sway, int Lean, int Trail);
