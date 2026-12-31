// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Carbon.Desktop.Abstractions.Configuration.Profiles;

/// <summary>Each character's favourite item ids.</summary>
public sealed class FavoriteMarks() : CharacterFacts<HashSet<uint>>("favorites")
{
    private protected override bool TryParse(string value, [MaybeNullWhen(false)] out HashSet<uint> result)
    {
        bool read = IdList.TryParse(value, out List<uint> ids);
        result = read ? [.. ids] : null;
        return read;
    }

    private protected override string Format(HashSet<uint> value) => IdList.Format(value);
}
