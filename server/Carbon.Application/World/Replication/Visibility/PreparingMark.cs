// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Replication.Visibility;

/// <summary>The mark of a body preparing a journey (ADR-187 D5).</summary>
internal sealed class PreparingMark : IReusableAttachment
{
    /// <summary>Gets or sets whether the body prepares.</summary>
    public bool IsOn { get; set; }

    /// <inheritdoc/>
    public void ResetForReuse() => this.IsOn = false;
}
