// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Creatures.Fighting;

/// <summary>
/// The answer to "what now": this attack, or else closer or farther. The footing stands with the attack as well as
/// without one, because an attack can still be refused when it begins (a silenced caster) and the fighter then moves.
/// </summary>
/// <param name="ProfileId">The attack to carry out, or <see langword="null"/> when none is ready and in reach.</param>
/// <param name="Footing">Where to move when no attack starts.</param>
internal readonly record struct AttackChoice(ushort? ProfileId, Footing Footing);
