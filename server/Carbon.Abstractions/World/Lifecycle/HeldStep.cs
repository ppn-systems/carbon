// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Economy.Handover;

namespace Carbon.Abstractions.World.Lifecycle;

/// <summary>What a world holds of a character while the commit of a handover is under way (ADR-182 D3).</summary>
/// <param name="CharacterId">Whose saves are held.</param>
/// <param name="Record">The character as the commit writes it.</param>
/// <param name="PriorWrites">The older saves the commit waits for.</param>
/// <param name="Handover">What was taken and what comes.</param>
public sealed record HeldStep(Guid CharacterId, CharacterRecord Record, Task PriorWrites, GoodsHandover Handover);
