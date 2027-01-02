// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Blasts;

/// <summary>A charge that burns: whose it is, where it lies and when it goes off. It is never saved (ADR-228 D9).</summary>
/// <param name="Thrower">The character who threw it.</param>
/// <param name="At">Where it lies, in world units.</param>
/// <param name="BlastTick">The tick it goes off.</param>
/// <param name="Charge">What it does.</param>
internal readonly record struct LitCharge(Guid Thrower, Vector2 At, ulong BlastTick, ItemChargeConfig Charge);
