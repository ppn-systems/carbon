// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using Carbon.Progression.Skills;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A skill's summary promises haste or a cleanse only when the skill's data gives it.</summary>
public sealed class SkillTextTests
{
    [Theory]
    [InlineData("en", "haste", "cleanse")]
    [InlineData("vi", "tăng tốc", "giải")]
    public void Summaries_PromiseOnlyWhatTheSkillGives(string language, string haste, string cleanse)
    {
        string[] lines = File.ReadAllLines(Path.Combine(RepositoryPaths.Root, "resources", "localization", language + ".ini"));
        foreach (SkillDefinition skill in SkillBookCatalog.Embedded.All.ToArray().Where(static s => !s.IsPassive))
        {
            string prefix = skill.Code + ".summary = ";
            string summary = lines.Single(l => l.StartsWith(prefix, StringComparison.Ordinal))[prefix.Length..];
            if (summary.Contains(haste, StringComparison.OrdinalIgnoreCase))
            {
                new[] { skill.ProcEffectKey, skill.Tier3BonusEffectKey }.Should().Contain("war_haste", "{0} says haste", skill.Code);
            }

            if (summary.Contains(cleanse, StringComparison.OrdinalIgnoreCase))
            {
                (skill.Tier2CleanseEffects?.Length ?? 0).Should().BePositive("{0} says it cleanses", skill.Code);
            }
        }
    }
}
