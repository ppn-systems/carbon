// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;

namespace Carbon.Configuration;

/// <summary>Says which config document or mod script an <see cref="InvalidDataException"/> is about.</summary>
public static class RefusedConfigFile
{
    private const string Key = "carbon.file";

    /// <summary>Creates the failure for <paramref name="file"/>.</summary>
    /// <param name="file">The refused file as the operator knows it, such as <c>skills.json</c>.</param>
    /// <param name="message">Why it was refused.</param>
    /// <param name="inner">The failure underneath, if one was thrown.</param>
    public static InvalidDataException Because(string file, string message, Exception? inner = null)
    {
        InvalidDataException refused = new(message, inner);
        refused.Data[Key] = file;
        return refused;
    }

    /// <summary>Gets the file <paramref name="failure"/> names, or <see langword="null"/> when it names none.</summary>
    public static string? NameIn(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return failure.Data[Key] as string;
    }
}
