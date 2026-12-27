// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Contracts.Identity.Characters;
using static Carbon.Progression.Races.RaceFields;

namespace Carbon.Progression.Races;

/// <summary>Judges the appearance options of one race and reads the palettes of their choices.</summary>
internal static class AppearanceCompiler
{
    private const int MaxChoices = 256;
    private const int MaxColors = 4;

    public static AppearanceOptionDefinition[] Compile(IReadOnlyList<AppearanceOptionDefinition> options, string at)
    {
        if (options.Count > CharacterLook.MaxOptions)
        {
            throw Refuse($"{at}.options allows at most {CharacterLook.MaxOptions} options.");
        }

        HashSet<string> codes = new(StringComparer.Ordinal);
        AppearanceOptionDefinition[] compiled = new AppearanceOptionDefinition[options.Count];
        for (int o = 0; o < compiled.Length; o++)
        {
            AppearanceOptionDefinition option = options[o] ?? throw Refuse($"{at}.options[{o}] is null.");
            string oat = $"{at}.options[{o}]";
            RequireCode(option.Code, $"{oat}.code");
            RequireKey(option.NameKey, $"{oat}.nameKey");
            RequireCode(option.Role, $"{oat}.role");
            if (!codes.Add(option.Code))
            {
                throw Refuse($"{oat} repeats option code '{option.Code}'.");
            }

            compiled[o] = option with { Choices = CompileChoices(option.Choices, oat) };
        }

        return compiled;
    }

    private static AppearanceChoiceDefinition[] CompileChoices(IReadOnlyList<AppearanceChoiceDefinition> choices, string at)
    {
        if (choices.Count is 0 or > MaxChoices)
        {
            throw Refuse($"{at}.choices needs 1..{MaxChoices} choices.");
        }

        bool isPart = choices[0]?.Part is not null;
        AppearanceChoiceDefinition[] compiled = new AppearanceChoiceDefinition[choices.Count];
        for (int c = 0; c < compiled.Length; c++)
        {
            AppearanceChoiceDefinition choice = choices[c] ?? throw Refuse($"{at}.choices[{c}] is null.");
            compiled[c] = CompileChoice(choice, isPart, $"{at}.choices[{c}]");
        }

        return compiled;
    }

    private static AppearanceChoiceDefinition CompileChoice(AppearanceChoiceDefinition choice, bool isPart, string at)
    {
        RequireKey(choice.NameKey, $"{at}.nameKey");
        if (isPart)
        {
            if (choice.Part is null || choice.Colors.Count != 0)
            {
                throw Refuse($"{at} must name a 'part' and no 'colors', like the option's first choice.");
            }

            RequireCode(choice.Part, $"{at}.part");
            return choice;
        }

        if (choice.Part is not null || choice.Colors.Count is 0 or > MaxColors)
        {
            throw Refuse($"{at} must carry 1..{MaxColors} 'colors' and no 'part', like the option's first choice.");
        }

        uint[] rgb = new uint[choice.Colors.Count];
        for (int i = 0; i < rgb.Length; i++)
        {
            string hex = choice.Colors[i];
            if (hex is null || hex.Length != 7 || hex[0] != '#' ||
                !uint.TryParse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb[i]))
            {
                throw Refuse($"{at}.colors[{i}] must be '#RRGGBB'.");
            }
        }

        return choice with { Rgb = rgb };
    }
}
