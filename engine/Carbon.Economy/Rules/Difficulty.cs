// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Rules;

/// <summary>How hard a singleplayer world is (ADR-202 D3). The numbers of each are in <see cref="DifficultyNumbers"/>.</summary>
public enum Difficulty : byte
{
    /// <summary>"Thư giãn": nothing is lost at death and monsters hit softer.</summary>
    Relaxed = 0,

    /// <summary>"Chuẩn": the game as it is.</summary>
    Standard = 1,

    /// <summary>"Khắc nghiệt": death costs more, monsters are tougher and drops are better.</summary>
    Harsh = 2,
}
