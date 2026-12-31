// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Combat.Attacks;

/// <summary>The attacker as it takes aim.</summary>
/// <param name="From">Where it stands.</param>
/// <param name="SecondsLeft">Time left until the wind-up ends.</param>
/// <param name="Accuracy">Share of the lead it takes.</param>
internal readonly record struct Aimer(Vector2 From, float SecondsLeft, float Accuracy);
