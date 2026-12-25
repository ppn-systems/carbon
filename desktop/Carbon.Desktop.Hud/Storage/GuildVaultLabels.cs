// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Storage;

/// <summary>
/// The guild vault window's strings, built when the pushed vault, the pending donation or the language changes, so that
/// drawing an unchanged window allocates nothing.
/// </summary>
internal sealed class GuildVaultLabels
{
    private readonly string[] _donate = new string[GuildVaultLayout.DonateButtons];
    private GuildVaultContents? _vault;
    private int _confirm;
    private int _version;
    private string[] _log = [];
    private string[] _fullLog = [];

    /// <summary>Gets the title.</summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>Gets the progress line.</summary>
    public string Progress { get; private set; } = string.Empty;

    /// <summary>Gets the withdrawals line.</summary>
    public string Withdrawals { get; private set; } = string.Empty;

    /// <summary>Gets the donate button labels.</summary>
    public ReadOnlySpan<string> Donate => _donate;

    /// <summary>Gets the label of the button that sends the donation asked about, or nothing.</summary>
    public string Confirm { get; private set; } = string.Empty;

    /// <summary>Gets the log lines, newest first.</summary>
    public ReadOnlySpan<string> Log => _log;

    /// <summary>Gets the log lines uncut, for the tooltip of a line that did not fit.</summary>
    public ReadOnlySpan<string> FullLog => _fullLog;

    /// <summary>Rebuilds the strings when something they show has changed.</summary>
    /// <param name="vault">The vault shown.</param>
    /// <param name="confirm">Donate button awaiting its second click, or -1.</param>
    /// <param name="inventory">Names the items in the log.</param>
    /// <param name="font">Font the log lines are cut to fit, or <see langword="null"/> to leave them whole.</param>
    /// <param name="logWidth">Room for one log line.</param>
    public void Refresh(GuildVaultContents vault, int confirm, IWorldInventoryView inventory, BitmapFont? font, float logWidth)
    {
        ArgumentNullException.ThrowIfNull(vault);
        ArgumentNullException.ThrowIfNull(inventory);
        int version = GameText.Current.Version;
        if (ReferenceEquals(_vault, vault) && _confirm == confirm && _version == version)
        {
            return;
        }

        _vault = vault;
        _confirm = confirm;
        _version = version;
        this.Title = GameText.Format("guild_vault.title", new TextArg("level", vault.Level.ToString(CultureInfo.InvariantCulture)));
        this.Progress = GuildVaultText.Progress(vault);
        this.Withdrawals = GuildVaultText.Withdrawals(vault.WithdrawalsLeft);
        for (int i = 0; i < _donate.Length; i++)
        {
            _donate[i] = GuildVaultText.DonateLabel(vault, i, confirming: false);
        }

        this.Confirm = confirm >= 0 ? GuildVaultText.DonateLabel(vault, confirm, confirming: true) : string.Empty;

        _log = new string[vault.Log.Count];
        _fullLog = new string[vault.Log.Count];
        for (int i = 0; i < _log.Length; i++)
        {
            GuildVaultLine line = vault.Log[i];
            string item = line.ItemId == 0u ? string.Empty : inventory.Items.GetDisplayName(line.ItemId);
            string text = GuildVaultText.LogLine(in line, item);
            _fullLog[i] = text;
            _log[i] = font is null ? text : NineSliceUiSkin.TruncateToWidth(font, text, logWidth, UiMetrics.CaptionScale);
        }
    }
}
