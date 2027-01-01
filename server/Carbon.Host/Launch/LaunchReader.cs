// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Host.Launch.Parsing;
using Carbon.Runtime.Launch;

namespace Carbon.Host.Launch;

/// <summary>Reads what the server runs with. The order of the sources and rules stands here and nowhere else.</summary>
public static class LaunchReader
{
    /// <summary>The file, then the variables, then the arguments, then the rules of singleplayer, then the check.</summary>
    /// <param name="file">The <c>[HostRuntime]</c> section; it is not changed.</param>
    /// <param name="readEnv">Environment variable reader.</param>
    /// <param name="args">Arguments of <c>Carbon.Host</c>; one wins over a variable.</param>
    /// <returns>The launch.</returns>
    /// <exception cref="RefusedSettingException">A variable or argument is not one the server understands, or the whole cannot run.</exception>
    public static ServerLaunch Read(HostRuntimeOptions file, Func<string, string?> readEnv, string[]? args = null)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(readEnv);

        VariableReader variables = new(readEnv);
        LaunchDraft draft = VariableOverrides.Apply(FileLaunch.Draft(file), variables);
        draft = draft with
        {
            Launch = draft.Launch with
            {
                Entropy = GameplayEntropyVariables.Apply(draft.Launch.Entropy, variables),
                Debug = DebugVariables.Read(variables),
            },
        };
        draft = ArgumentOverrides.Apply(draft, args ?? []);
        return LaunchCheck.Apply(SingleplayerRules.Apply(draft));
    }
}
