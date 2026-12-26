// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Configuration;

namespace Carbon.Desktop.Tests;

/// <summary>The only part that knows where a value is kept. What the record expects does not depend on it.</summary>
public sealed partial class EnvironmentWordRecordTests
{
    private static Dictionary<string, string> Read(Func<string, string?> get)
    {
        DesktopOptions o = DesktopOptions.FromEnvironment(get);
        return new()
        {
            ["language"] = Text(o.Language),
            ["tileSize"] = Text(o.TileSize),
            ["focusTile"] = Text(o.FocusTileX) + "," + Text(o.FocusTileY),
            ["focusBiome"] = Text(o.FocusBiome),
            ["macroView"] = Text(o.MacroView),
            ["startHour"] = Text(o.StartHour),
            ["dayLength"] = Text(o.DayLengthSeconds),
            ["rain"] = Text(o.WeatherRainOverride),
            ["weatherPast"] = Text(o.WeatherPast),
            ["timeScale"] = Text(o.TimeScale),
            ["screenshotPath"] = Text(o.ScreenshotPath),
            ["picturesFolder"] = Text(o.PicturesFolder),
            ["mapsDirectory"] = Text(o.MapsDirectory),
            ["captureFrames"] = Text(o.CaptureFrames),
            ["autoExit"] = Text(o.AutoExit),
            ["captureMouse"] = Text(o.CaptureMouse),
            ["frameStats"] = Text(o.FrameStatsFrames),
            ["quality"] = Text(o.GraphicsQualityOverride),
            ["windowSize"] = Text(o.WindowSize),
            ["menuMotion"] = Text(o.MenuMotion),
            ["openTrader"] = Text(o.OpenTrader),
            ["tradePreview"] = Text(o.TradePreview),
            ["openFurnace"] = Text(o.OpenFurnace),
            ["playerTrade"] = Text(o.PlayerTradeAuto),
            ["mail"] = Text(o.MailAuto),
            ["duel"] = Text(o.DuelAuto),
            ["war"] = Text(o.GuildWarAuto),
            ["warShot"] = Text(o.GuildWarCapture),
            ["party"] = Text(o.PartyAuto),
            ["partyShot"] = Text(o.PartyCapture),
            ["rift"] = Text(o.RiftAuto),
            ["riftShot"] = Text(o.RiftCapture),
            ["openRepair"] = Text(o.OpenRepair),
            ["repairPreview"] = Text(o.RepairPreview),
            ["forgePreview"] = Text(o.ForgePreview),
            ["enchantPreview"] = Text(o.EnchantPreview),
            ["autoWalk"] = Text(o.AutoWalk),
            ["autoWalkSeconds"] = Text(o.AutoWalkSeconds),
            ["autoAttack"] = Text(o.AutoAttackSeconds),
            ["captureModal"] = Text(o.CaptureModal),
            ["captureSubject"] = Text(o.CaptureSubject),
            ["captureScene"] = Text(o.CaptureScene),
            ["uiPreview"] = Text(o.UiPreview),
            ["serverHost"] = Text(o.ServerHost),
            ["serverPort"] = Text(o.ServerTcpPort),
            ["autoLogin"] = Text(o.AutoLogin),
            ["serverKey"] = Text(o.ServerPublicKeyHex),
            ["username"] = Text(o.Username),
            ["password"] = Text(o.Password),
            ["character"] = Text(o.CharacterName),
            ["characterBody"] = Text(o.CharacterBodyCode),
            ["accountFile"] = Text(o.AccountFile),
            ["configCache"] = Text(o.ConfigCacheDirectory),
            ["packCache"] = Text(o.ServerAssetCacheDirectory),
            ["worlds"] = Text(o.WorldsDirectory),
            ["userServers"] = Text(o.UserServersFile),
            ["hostBinary"] = Text(o.HostBinaryPath),
            ["mods"] = Text(o.ModsDirectory),
        };
    }
}
