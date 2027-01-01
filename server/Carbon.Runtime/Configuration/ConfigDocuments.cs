// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Configuration;

namespace Carbon.Runtime.Configuration;

/// <summary>Names the config document a refusal is about, so the operator is told which file to open.</summary>
internal static class ConfigDocuments
{
    /// <summary>
    /// Runs <paramref name="read"/>, which reads <paramref name="fileName"/>. A refusal that names no file comes out as an
    /// <see cref="InvalidDataException"/> naming this one, with its sentence as it was.
    /// </summary>
    public static T Read<T>(string fileName, Func<T> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        try
        {
            return read();
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or KeyNotFoundException or ArgumentException or FormatException
            or InvalidOperationException)
        {
            if (RefusedConfigFile.NameIn(ex) is not null)
            {
                throw;
            }

            throw RefusedConfigFile.Because(fileName, ex.Message, ex);
        }
    }
}
