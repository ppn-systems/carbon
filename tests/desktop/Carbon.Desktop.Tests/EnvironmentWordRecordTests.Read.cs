// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.ScreenshotTool;

namespace Carbon.Desktop.Tests;

/// <summary>The only part that knows where a value is kept. What the record expects does not depend on it.</summary>
public sealed partial class EnvironmentWordRecordTests
{
    // One player's folder for every start, so that only what a variable changes differs.
    private static readonly PathOptions s_paths = TestMachine.Paths();

    private static Dictionary<string, string> Read(Func<string, string?> get)
    {
        DesktopOptions o = DesktopOptions.FromEnvironment(s_paths, TestMachine.Resources, get);
        ToolWords tool = ToolWords.Read(get);
        return new()
        {
            ["language"] = Text(o.View.Language),
            ["tileSize"] = Text(o.View.TileSize),
            ["focusTile"] = Text(o.View.FocusTile?.X) + "," + Text(o.View.FocusTile?.Y),
            ["focusBiome"] = Text(o.View.FocusBiome),
            ["macroView"] = Text(o.View.MacroView),
            ["startHour"] = Text(o.View.StartHour),
            ["dayLength"] = Text(o.View.DayLengthSeconds),
            ["rain"] = Text(o.View.WeatherRainOverride),
            ["weatherPast"] = Text(o.View.WeatherPast),
            ["timeScale"] = Text(o.View.TimeScale),
            ["screenshotPath"] = Text(tool.ScreenshotPath),
            ["picturesFolder"] = Text(o.Paths.PicturesFolder),
            ["mapsDirectory"] = Text(o.Paths.MapsDirectory),
            ["captureFrames"] = Text(o.Automation.CaptureFrames),
            ["autoExit"] = Text(o.Automation.AutoExit),
            ["captureMouse"] = Text(tool.CaptureMouse),
            ["frameStats"] = Text(o.Automation.FrameStatsFrames),
            ["quality"] = Text(o.View.GraphicsQualityOverride),
            ["windowSize"] = Text(o.View.WindowSize),
            ["menuMotion"] = Text(o.View.MenuMotion),
            ["openTrader"] = Text(o.Automation.OpenTrader),
            ["tradePreview"] = Text(o.Automation.TradePreview),
            ["openFurnace"] = Text(o.Automation.OpenFurnace),
            ["playerTrade"] = Text(o.Automation.PlayerTradeAuto),
            ["mail"] = Text(o.Automation.MailAuto),
            ["duel"] = Text(o.Automation.DuelAuto),
            ["war"] = Text(o.Automation.GuildWarAuto),
            ["warShot"] = Text(o.Automation.GuildWarCapture),
            ["party"] = Text(o.Automation.PartyAuto),
            ["partyShot"] = Text(o.Automation.PartyCapture),
            ["rift"] = Text(o.Automation.RiftAuto),
            ["riftShot"] = Text(o.Automation.RiftCapture),
            ["openRepair"] = Text(o.Automation.OpenRepair),
            ["repairPreview"] = Text(o.Automation.RepairPreview),
            ["forgePreview"] = Text(o.Automation.ForgePreview),
            ["enchantPreview"] = Text(o.Automation.EnchantPreview),
            ["autoWalk"] = Text(o.Automation.AutoWalk),
            ["autoWalkSeconds"] = Text(o.Automation.AutoWalkSeconds),
            ["autoAttack"] = Text(o.Automation.AutoAttackSeconds),
            ["captureModal"] = Text(o.Automation.CaptureModal),
            ["captureSubject"] = Text(tool.CaptureSubject),
            ["captureScene"] = Text(tool.CaptureScene),
            ["uiPreview"] = Text(o.Automation.UiPreview),
            ["serverHost"] = Text(o.Server.ServerHost),
            ["serverPort"] = Text(o.Server.ServerTcpPort),
            ["autoLogin"] = Text(o.Server.AutoLogin),
            ["serverKey"] = Text(o.Server.ServerPublicKeyHex),
            ["username"] = Text(o.Server.Username),
            ["password"] = Text(o.Server.Password),
            ["character"] = Text(o.Server.CharacterName),
            ["characterBody"] = Text(o.Server.CharacterBodyCode),
            ["accountFile"] = Text(o.Paths.AccountFile),
            ["configCache"] = Text(o.Paths.ConfigCacheDirectory),
            ["packCache"] = Text(o.Paths.ServerAssetCacheDirectory),
            ["worlds"] = Text(o.Paths.WorldsDirectory),
            ["userServers"] = Text(o.Paths.UserServersFile),
            ["hostBinary"] = Text(o.Paths.HostBinaryPath),
            ["mods"] = Text(o.Paths.ModsDirectory),
        };
    }
}
