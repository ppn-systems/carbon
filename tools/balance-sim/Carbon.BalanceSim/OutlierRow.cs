// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>One monster's fight against the simulated character mid-band.</summary>
/// <param name="Level">Equivalent monster stage.</param>
/// <param name="Monster">Monster id.</param>
/// <param name="Biomes">Biomes it spawns in.</param>
/// <param name="TimeToKill">Seconds to kill.</param>
/// <param name="TimeToDie">Seconds to die.</param>
/// <param name="Ratio">TTK over the stage median.</param>
internal sealed record OutlierRow(int Level, string Monster, string Biomes, double TimeToKill, double TimeToDie, double Ratio);
