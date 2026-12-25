// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;

namespace Carbon.Configuration.Modding.Scripting;

/// <summary>
/// A slash command that two mods declare. A command belongs to one mod, so the scripts are refused; the refusal carries
/// who the two are, so that whoever shows it can name them in its own words.
/// </summary>
/// <param name="FirstModId">The mod whose rule was read first.</param>
/// <param name="SecondModId">The other mod.</param>
/// <param name="Command">The command word, without the slash.</param>
public sealed record SharedScriptCommand(string FirstModId, string SecondModId, string Command)
{
    private const string Key = "carbon.shared_command";

    /// <summary>Gets what <paramref name="failure"/> carries, or <see langword="null"/> when it refused for another reason.</summary>
    public static SharedScriptCommand? In(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return failure.Data[Key] as SharedScriptCommand;
    }

    /// <summary>Creates the refusal, about <paramref name="file"/> of the second mod.</summary>
    internal InvalidDataException Refuse(string file)
    {
        InvalidDataException refused = RefusedConfigFile.Because(
            file,
            $"Command '/{this.Command}' is declared by mod '{this.FirstModId}' and mod '{this.SecondModId}'; a command belongs to one mod.");
        refused.Data[Key] = this;
        return refused;
    }
}
