// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Application.World.Combat.Skills;

/// <summary>The way of one cast: where the caster stood, which way they pointed, and the spot it lands on.</summary>
internal readonly record struct SkillShot(Vector2 Origin, Vector2 Direction, Vector2 Center);
