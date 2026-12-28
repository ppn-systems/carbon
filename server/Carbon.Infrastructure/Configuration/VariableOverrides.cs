// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Simulation.Clock;

namespace Carbon.Infrastructure.Configuration;

/// <summary>The second source of a launch: the operator's <c>CARBON_*</c> variables, over the file.</summary>
internal static class VariableOverrides
{
    public static LaunchDraft Apply(LaunchDraft draft, VariableReader variables)
    {
        RefuseAnotherTickRate(variables);
        ServerLaunch launch = draft.Launch;
        launch = launch with
        {
            Database = Database(launch.Database, variables),
            WorldSeed = variables.Number("CARBON_WORLD_SEED", 0UL, ulong.MaxValue) ?? launch.WorldSeed,
            Listeners = Listeners(launch.Listeners, variables),
            Content = Content(launch.Content, variables),
            Accounts = Accounts(launch.Accounts, variables),
            ParentPid = (int?)variables.Number("CARBON_PARENT_PID", 1UL, int.MaxValue) ?? launch.ParentPid,
        };

        return draft with
        {
            Launch = launch,
            AsksSingleplayer = variables.Switch("CARBON_SINGLEPLAYER") ?? draft.AsksSingleplayer,
            Sidecar = Sidecar(draft.Sidecar, variables),
        };
    }

    private static DatabaseSettings Database(DatabaseSettings file, VariableReader variables) =>
        file with
        {
            Provider = variables.Word<DatabaseProvider>(
                "CARBON_DB_PROVIDER", [("sqlite", DatabaseProvider.Sqlite), ("postgres", DatabaseProvider.Postgres)], quote: false) ?? file.Provider,
            ConnectionString = variables.Text("CARBON_DB_CONNECTION") ?? file.ConnectionString,
        };

    private static ListenerSettings Listeners(ListenerSettings file, VariableReader variables)
    {
        ushort? webSocketPort = (ushort?)variables.Number("CARBON_WS_PORT", 0UL, ushort.MaxValue);
        return file with
        {
            TcpPort = (ushort?)variables.Number("CARBON_TCP_PORT", 1UL, ushort.MaxValue) ?? file.TcpPort,
            UdpPort = (ushort?)variables.Number("CARBON_UDP_PORT", 1UL, ushort.MaxValue) ?? file.UdpPort,
            WebSocketHost = variables.Text("CARBON_WS_HOST") ?? file.WebSocketHost,
            WebSocketPort = webSocketPort ?? file.WebSocketPort,
            WebSocketEnabled = webSocketPort is { } port ? port > 0 : file.WebSocketEnabled,
            WebSocketPath = variables.Text("CARBON_WS_PATH") ?? file.WebSocketPath,
        };
    }

    private static ContentSettings Content(ContentSettings file, VariableReader variables) =>
        file with
        {
            ConfigDirectory = variables.Text("CARBON_CONFIG_DIR") ?? file.ConfigDirectory,
            ModsDirectory = variables.Text("CARBON_MODS_DIR") ?? file.ModsDirectory,
            HotReload = variables.Switch("CARBON_CONFIG_HOT_RELOAD") ?? file.HotReload,
        };

    private static AccountSettings Accounts(AccountSettings file, VariableReader variables) =>
        file with
        {
            Owners = variables.Text("CARBON_OWNER_ACCOUNTS") ?? file.Owners,
            MaxRegistrationsPerAddress = (int?)variables.Number("CARBON_MAX_REGISTRATIONS_PER_ADDRESS", 0UL, int.MaxValue)
                ?? file.MaxRegistrationsPerAddress,
        };

    private static SingleplayerSettings Sidecar(SingleplayerSettings asked, VariableReader variables) =>
        asked with
        {
            Secret = variables.Text("CARBON_SINGLEPLAYER_SECRET") ?? asked.Secret,
            AllowCheats = variables.Switch("CARBON_SINGLEPLAYER_ALLOW_CHEATS") ?? asked.AllowCheats,
            GameMode = variables.Word<GameMode>(
                "CARBON_SINGLEPLAYER_DEFAULT_GAMEMODE",
                [("survival", GameMode.Survival), ("creative", GameMode.Creative), ("0", GameMode.Survival), ("1", GameMode.Creative)])
                ?? asked.GameMode,
            Rules = RuleVariables.Read(variables) ?? asked.Rules,
            EndFile = variables.Text("CARBON_SINGLEPLAYER_END_FILE") ?? asked.EndFile,
            WorldName = variables.Text("CARBON_SINGLEPLAYER_WORLD_NAME") ?? asked.WorldName,
            CallTo = variables.Text("CARBON_SINGLEPLAYER_CALL_TO") ?? asked.CallTo,
        };

    // The setting is gone; a deployment that still asks for another rate must not start as if it got it.
    private static void RefuseAnotherTickRate(VariableReader variables)
    {
        string rate = FixedTickClock.WorldTickRate.ToString(CultureInfo.InvariantCulture);
        if (variables.Text("CARBON_TICK_RATE") is { } set && !string.Equals(set, rate, StringComparison.Ordinal))
        {
            throw new RefusedSettingException(
                $"CARBON_TICK_RATE is no longer a setting: the world runs at {rate} ticks a second, the rate monsters are timed in. Remove the variable.");
        }
    }
}
