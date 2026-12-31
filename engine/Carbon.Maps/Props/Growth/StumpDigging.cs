// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Props.Growth;

/// <summary>How hard a stump is to dig up (ADR-040 D1); a pickaxe digs at its full damage.</summary>
/// <param name="BareHandDamage">Damage of a bare-hand strike on a stump.</param>
/// <param name="AxeEfficiency">Share (0..1) of an axe's wood damage it deals to a stump.</param>
public readonly record struct StumpDigging(float BareHandDamage, float AxeEfficiency);
