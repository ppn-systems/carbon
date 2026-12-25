// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building.Defence;

/// <summary>What a step of a raid's clock decided (ADR-096).</summary>
public enum RaidVerdict
{
    /// <summary>The second is not over.</summary>
    Waiting,

    /// <summary>A full second has passed: the raid is judged.</summary>
    SecondPassed,

    /// <summary>The wave goes on.</summary>
    Fighting,

    /// <summary>The next wave comes, because this one is slain or its time is up.</summary>
    NextWave,

    /// <summary>The last wave is over.</summary>
    Won,

    /// <summary>Nobody entitled stayed near for the whole grace.</summary>
    Abandoned,

    /// <summary>The guard post no longer stands.</summary>
    PostFallen,
}
