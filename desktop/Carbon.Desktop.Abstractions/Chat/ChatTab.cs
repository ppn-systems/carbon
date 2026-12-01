// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>A chat panel tab (ADR-058); <see cref="All"/> shows every channel.</summary>
public enum ChatTab : byte
{
    /// <summary>Every line.</summary>
    All = 0,

    /// <summary>World lines.</summary>
    World = 1,

    /// <summary>Nearby lines.</summary>
    Nearby = 2,

    /// <summary>Whispers in and out.</summary>
    Whisper = 3,

    /// <summary>Guild lines.</summary>
    Guild = 4,

    /// <summary>System lines.</summary>
    System = 5,
}
