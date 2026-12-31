// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Networking.Core.Companions;

/// <summary>
/// How one pet has been standing: how long, whether it is wet and whom it looks at. It only holds this;
/// <see cref="PetSettling"/> decides it. It says how the pet is drawn; the server knows nothing of it.
/// </summary>
internal sealed class PetRepose
{
    /// <summary>Gets or sets how long it has stood dry without moving, fighting or shaking.</summary>
    public float StillSeconds { get; set; }

    /// <summary>Gets or sets whether it has been in water and has not shaken since.</summary>
    public bool IsWet { get; set; }

    /// <summary>Gets or sets for how long it has been shaking; negative while it is not.</summary>
    public float ShakeSeconds { get; set; } = -1f;

    /// <summary>Gets or sets where it looks while it sits; <see langword="null"/> to keep its own way.</summary>
    public Vector2? Look { get; set; }

    /// <summary>Gets for how long it has been sitting; negative while it has not stood long enough.</summary>
    public float SitSeconds => this.StillSeconds - PetSettling.SitAfterSeconds;

    /// <summary>Gets or sets the seconds since it last swung at something.</summary>
    public float SinceSwing { get; set; } = float.PositiveInfinity;

    /// <summary>Gets or sets for how long it has been glad; negative while it is not.</summary>
    public float GladSeconds { get; set; } = -1f;

    /// <summary>Gets or sets the seconds since it was last glad.</summary>
    public float SinceGlad { get; set; } = float.PositiveInfinity;

    /// <summary>Gets or sets whether it has swung in a fight whose end it has not yet marked.</summary>
    public bool Fought { get; set; }

    /// <summary>Gets what the pet is drawn doing.</summary>
    public PetPosture Posture =>
        this.GladSeconds >= 0f ? new PetPosture(PetAct.Glad, this.GladSeconds)
        : this.ShakeSeconds >= 0f ? new PetPosture(PetAct.Shakes, this.ShakeSeconds)
        : !this.IsWet && this.SitSeconds >= 0f ? new PetPosture(PetAct.Sits, this.SitSeconds)
        : default;

    /// <summary>Gets which way the pet is drawn: where it looks, or <paramref name="heading"/> while it looks nowhere.</summary>
    public Vector2 Facing(Vector2 heading) => this.Look ?? heading;
}
