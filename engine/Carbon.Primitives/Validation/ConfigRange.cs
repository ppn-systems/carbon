// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;

namespace Carbon.Primitives.Validation;

/// <summary>The bounds check of a tuned number read from a config document.</summary>
public static class ConfigRange
{
    /// <summary>Throws unless <paramref name="value"/> is finite and inside [<paramref name="min"/>, <paramref name="max"/>].</summary>
    /// <param name="value">The value read.</param>
    /// <param name="min">Lowest allowed.</param>
    /// <param name="max">Highest allowed.</param>
    /// <param name="file">Document name, for the message.</param>
    /// <param name="name">Field path, for the message.</param>
    /// <exception cref="InvalidDataException">The value is outside the range.</exception>
    public static void Require(float value, float min, float max, string file, string name)
    {
        if (!float.IsFinite(value) || value < min || value > max)
        {
            throw new InvalidDataException($"{file} '{name}' = {value} is outside [{min}, {max}].");
        }
    }
}
