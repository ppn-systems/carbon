// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Configuration.Profiles;

/// <summary>The skill training last seen running for each character, kept until its end has been told.</summary>
public sealed class TrainingMarks() : CharacterFacts<PendingTraining>("training")
{
    private protected override bool TryParse(string value, out PendingTraining result)
    {
        string[] parts = value.Split(',', System.StringSplitOptions.TrimEntries);
        result = default;
        if (parts.Length != 2 || !ushort.TryParse(parts[0], out ushort skill) || !byte.TryParse(parts[1], out byte rank))
        {
            return false;
        }

        result = new PendingTraining(skill, rank);
        return true;
    }

    private protected override string Format(PendingTraining value) => $"{SettingText.Of(value.SkillId)},{SettingText.Of(value.Rank)}";
}
