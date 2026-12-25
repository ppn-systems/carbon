// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>A character's strength against same-level content.</summary>
/// <param name="MaxHealth">Max health.</param>
/// <param name="NormalTimeToKill">Mean seconds to kill a same-level normal monster.</param>
/// <param name="NormalTimeToDie">Mean seconds a same-level normal monster needs to kill the character.</param>
/// <param name="Boss">Fastest-killed land boss.</param>
/// <param name="BossTimeToKill">Seconds to kill it.</param>
/// <param name="BossTimeToDie">Seconds it needs to kill the character.</param>
/// <param name="Index">√(kills per second × seconds survived): offense and defense in one number.</param>
internal sealed record Power(double MaxHealth, double NormalTimeToKill, double NormalTimeToDie, string Boss, double BossTimeToKill, double BossTimeToDie, double Index);
