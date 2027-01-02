// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Tower;

/// <summary>
/// Health and damage every tower monster of one kind starts from, whatever its species, so that no floor is easier than
/// the one before (ADR-225 D2).
/// </summary>
/// <param name="Health">Health at level 1.</param>
/// <param name="Damage">Damage at level 1.</param>
public readonly record struct TowerStrength(float Health, float Damage);
