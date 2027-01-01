// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Hosting.Launch;
using System;
using System.Globalization;
using Carbon.Hosting.Launch.Settings;
using Carbon.Primitives.Random;

namespace Carbon.Host.Launch.Parsing;

/// <summary>
/// The gameplay secret, boot salt and key rotation period (ADR-026). A malformed secret or salt fails the boot instead of
/// silently falling back; no sentence holds its value.
/// </summary>
internal static class GameplayEntropyVariables
{
    public static GameplayEntropySettings Apply(GameplayEntropySettings file, VariableReader variables) =>
        file with
        {
            Secret = Secret(variables) ?? file.Secret,
            BootSalt = BootSalt(variables) ?? file.BootSalt,
            EpochSeconds = (int?)variables.Number("CARBON_GAMEPLAY_EPOCH_SECONDS", 1UL, int.MaxValue) ?? file.EpochSeconds,
        };

    private static GameplayKey? Secret(VariableReader variables)
    {
        if (variables.SecretText("CARBON_GAMEPLAY_SECRET") is not { } hex)
        {
            return null;
        }

        Span<byte> bytes = stackalloc byte[GameplayKey.SizeInBytes];
        if (hex.Length != GameplayKey.SizeInBytes * 2
            || Convert.FromHexString(hex, bytes, out _, out int written) != System.Buffers.OperationStatus.Done
            || written != GameplayKey.SizeInBytes
            || bytes.IndexOfAnyExcept((byte)0) < 0)
        {
            throw new RefusedSettingException(
                $"CARBON_GAMEPLAY_SECRET must be {GameplayKey.SizeInBytes * 2} hex characters (128 bits) and not all zero.");
        }

        GameplayKey secret = GameplayKey.FromBytes(bytes);
        bytes.Clear();
        return secret;
    }

    private static ulong? BootSalt(VariableReader variables) =>
        variables.SecretText("CARBON_GAMEPLAY_BOOT_SALT") is not { } raw
            ? null
            : ulong.TryParse(raw, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ulong salt)
                ? salt
                : throw new RefusedSettingException("CARBON_GAMEPLAY_BOOT_SALT must be up to 16 hex characters.");
}
