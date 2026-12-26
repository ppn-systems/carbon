// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Text;
using Carbon.Contracts.Social;
using Carbon.Primitives.Hashing;

namespace Carbon.Desktop.Hud.Social.Guild;

/// <summary>
/// Which crest a guild has: one of the fields and one of the devices, from a stable hash of the tag alone, so every client
/// draws the same and nothing is sent or stored.
/// </summary>
/// <param name="Field">Which of the <see cref="Fields"/> dark tones the shield is.</param>
/// <param name="Device">The sign on it.</param>
internal readonly record struct GuildCrest(int Field, GuildDevice Device)
{
    public const int Fields = 6;
    public const int Devices = 4;

    /// <summary>Gets the crest of <paramref name="tag"/>; a tag typed in small letters has the crest of the tag it becomes.</summary>
    public static GuildCrest For(ReadOnlySpan<char> tag)
    {
        Span<char> upper = stackalloc char[SocialLimits.MaxGuildTagLength];
        ReadOnlySpan<char> kept = tag[..Math.Min(tag.Length, upper.Length)];
        int length = Math.Max(0, kept.ToUpperInvariant(upper));
        Span<byte> bytes = stackalloc byte[SocialLimits.MaxGuildTagLength * 3];
        ulong hash = Fnv1a64.Hash(bytes[..Encoding.UTF8.GetBytes(upper[..length], bytes)]);
        return new GuildCrest((int)(hash % Fields), (GuildDevice)(hash / Fields % Devices));
    }
}
