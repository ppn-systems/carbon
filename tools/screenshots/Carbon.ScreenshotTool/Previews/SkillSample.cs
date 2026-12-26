// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.ScreenshotTool.Previews;

/// <summary>What one sample of the skills says beyond the six skills themselves.</summary>
/// <param name="FirstRank">The rank of the first skill, the one the windows open on.</param>
/// <param name="Mana">The mana held, of 80.</param>
/// <param name="Stamina">The stamina held, of 100.</param>
/// <param name="Cooldown">Seconds the second skill still waits; 0 for none.</param>
/// <param name="TrainingSkillId">The skill in training; 0 for none.</param>
/// <param name="TrainingRank">The rank trained for.</param>
/// <param name="TrainingFinishUtcMs">When the training ends.</param>
internal readonly record struct SkillSample(
    byte FirstRank = 5,
    float Mana = 80f,
    float Stamina = 100f,
    float Cooldown = 0f,
    ushort TrainingSkillId = 0,
    byte TrainingRank = 0,
    long TrainingFinishUtcMs = 0L);
