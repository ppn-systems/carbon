// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Carbon.Testing;

/// <summary>
/// The record of what a roller picked from fixed seeds: the same random numbers must give the same picks. The digest
/// was taken from the walks through the weights as they stood before <c>WeightedPick</c>.
/// </summary>
internal static class PickRecord
{
    /// <summary>The results a record holds.</summary>
    public const int Results = 200;

    /// <summary>Gets the digest of what <paramref name="roll"/> answers for the seeds 1 to <see cref="Results"/>.</summary>
    public static string Of(Func<ulong, string> roll)
    {
        StringBuilder text = new();
        for (ulong seed = 1; seed <= Results; seed++)
        {
            text.Append(seed.ToString(CultureInfo.InvariantCulture)).Append(':').Append(roll(seed)).Append('\n');
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }
}
