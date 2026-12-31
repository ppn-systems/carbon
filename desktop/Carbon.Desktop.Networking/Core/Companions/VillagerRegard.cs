// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Networking.Replication;

namespace Carbon.Desktop.Networking.Core.Companions;

/// <summary>
/// What one villager's eyes are on: how it has been standing, whom it watches and until when. It only holds this;
/// <see cref="VillagerAttention"/> decides it. It says how the villager is drawn; the server knows nothing of it.
/// </summary>
internal sealed class VillagerRegard
{
    /// <summary>Shortest and longest time a villager takes to notice the player, in seconds.</summary>
    internal const float NoticeMinSeconds = 0.08f;

    internal const float NoticeMaxSeconds = 0.2f;

    public VillagerRegard(ulong networkId) =>
        // Neighbouring ids notice at different moments.
        this.NoticeSeconds = NoticeMinSeconds + ((NoticeMaxSeconds - NoticeMinSeconds) * VillagerChance.Share(networkId, 0UL, 0L));

    /// <summary>Gets how long the player has to be near before this villager notices.</summary>
    public float NoticeSeconds { get; }

    /// <summary>Gets or sets where it looks; <see langword="null"/> while it looks where it goes.</summary>
    public Vector2? Look { get; set; }

    /// <summary>Gets or sets whether it watches the player.</summary>
    public bool WatchesHero { get; set; }

    /// <summary>Gets or sets how long the player has been within talking reach.</summary>
    public float WithinSeconds { get; set; }

    /// <summary>Gets or sets how long the player has been well beyond it.</summary>
    public float BeyondSeconds { get; set; }

    /// <summary>Gets or sets how long it has walked without a stop.</summary>
    public float WalkingSeconds { get; set; }

    /// <summary>Gets or sets how long it has stood without a step.</summary>
    public float StandingSeconds { get; set; }

    /// <summary>Gets or sets the neighbour it is exchanging a look with; 0 for none.</summary>
    public ulong PartnerId { get; set; }

    /// <summary>Gets or sets when that look ends, on the client's clock.</summary>
    public double MeetingEndsAt { get; set; }

    /// <summary>Gets or sets from when on it looks at a neighbour again, on the client's clock.</summary>
    public double NextMeetingAt { get; set; }

    /// <summary>Gets which way the villager is drawn: its gaze, or <paramref name="heading"/> while it has none.</summary>
    public Vector2 Facing(Vector2 heading) => this.Look ?? heading;
}
