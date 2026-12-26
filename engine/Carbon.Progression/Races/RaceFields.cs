// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Primitives.Validation;

namespace Carbon.Progression.Races;

/// <summary>How the fields of <c>races.json</c> that are codes, keys and paths are judged.</summary>
internal static class RaceFields
{
    public static InvalidDataException Refuse(string sentence) => new($"races.json {sentence}");

    public static void RequireCode(string? value, string at)
    {
        if (!IsCode(value))
        {
            throw Refuse($"{at} must match [a-z][a-z0-9_]{{0,31}} (was '{value}').");
        }
    }

    public static void RequireKey(string? value, string at)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 96)
        {
            throw Refuse($"{at} must be a localization key (dotted codes, at most 96 characters).");
        }

        foreach (string part in value.Split('.'))
        {
            if (!IsCode(part))
            {
                throw Refuse($"{at} must be a localization key of dotted codes (was '{value}').");
            }
        }
    }

    public static void RequireRigPath(string? value, string at)
    {
        if (string.IsNullOrEmpty(value) || !value.EndsWith(".cvg.json", StringComparison.Ordinal) ||
            value.Contains('\\', StringComparison.Ordinal) || value.StartsWith('/') || value.Contains("..", StringComparison.Ordinal) ||
            value.Contains(':', StringComparison.Ordinal))
        {
            throw Refuse($"{at} must be a relative '/'-separated .cvg.json path under the art root (was '{value}').");
        }
    }

    private static bool IsCode(string? value) => LowerSnakeCode.Matches(value, 1, 32, startsWithLetter: true);
}
