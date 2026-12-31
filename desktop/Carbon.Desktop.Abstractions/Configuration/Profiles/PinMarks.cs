// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace Carbon.Desktop.Abstractions.Configuration.Profiles;

/// <summary>Each character's pinned recipe ids, oldest first, at most <see cref="CharacterMarks.MaxPins"/>.</summary>
public sealed class PinMarks() : CharacterFacts<List<uint>>("pins")
{
    private protected override bool TryParse(string value, [MaybeNullWhen(false)] out List<uint> result)
    {
        bool read = IdList.TryParse(value, out List<uint> ids);
        result = read ? [.. ids.Distinct().Take(CharacterMarks.MaxPins)] : null;
        return read;
    }

    private protected override string Format(List<uint> value) => IdList.Format(value);
}
