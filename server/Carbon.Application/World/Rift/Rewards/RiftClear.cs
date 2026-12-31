// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Rift.Rewards;

/// <summary>What one member's clear of a tier counts as.</summary>
/// <param name="Paid">One of the day's rewards was taken for it.</param>
/// <param name="First">The tier is above every tier the character cleared before.</param>
internal readonly record struct RiftClear(bool Paid, bool First);
