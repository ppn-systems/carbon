// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Carbon.Desktop.Abstractions.Configuration.Profiles;

/// <summary>A list of item or recipe ids on one line, comma separated.</summary>
internal static class IdList
{
    public static bool TryParse(string value, out List<uint> ids)
    {
        ids = [];
        foreach (string part in value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (!uint.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint id) || id == 0)
            {
                return false;
            }

            ids.Add(id);
        }

        return true;
    }

    public static string Format(IEnumerable<uint> ids) => string.Join(',', ids.Select(static id => id.ToString(CultureInfo.InvariantCulture)));
}
