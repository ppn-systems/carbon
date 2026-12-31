// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge;

namespace Carbon.Desktop.Abstractions.World.Economy;

/// <summary>The server's answer to one repair request (ADR-028).</summary>
/// <param name="Status">Queue or world status.</param>
/// <param name="Error">Why the repair was refused (<see cref="RepairError.None"/> on success).</param>
/// <param name="SlotIndex">The slot the request named.</param>
/// <param name="Steps">Steps bought.</param>
public readonly record struct RepairOutcomeView(OpStatus Status, RepairError Error, ushort SlotIndex, byte Steps)
{
    /// <summary>Gets whether the repair ran.</summary>
    public bool IsOk => this.Status == OpStatus.Ok && this.Error == RepairError.None;
}
