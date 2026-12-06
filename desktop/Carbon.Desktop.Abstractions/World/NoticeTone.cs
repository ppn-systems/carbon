// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World;

/// <summary>How a HUD notice reads: its toast colour and how long it stays.</summary>
public enum NoticeTone : byte
{
    /// <summary>Neutral information.</summary>
    Info,

    /// <summary>Something good happened (a pickup, a successful craft, a level).</summary>
    Success,

    /// <summary>The action could not be done, or something needs attention soon.</summary>
    Warning,

    /// <summary>Something was lost or broke.</summary>
    Error,
}
