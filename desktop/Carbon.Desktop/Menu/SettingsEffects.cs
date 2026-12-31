// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Ui.Fonts;

namespace Carbon.Desktop.Menu;

/// <summary>
/// What a change of the settings does to the running game, in the menus and over a world alike: the sound, the UI scale and
/// fonts, the key names and the backdrop.
/// </summary>
internal sealed class SettingsEffects : IDisposable
{
    private readonly UiSettingsStore _store;
    private readonly UiScaleState _ui;
    private readonly GameAudio? _audio;
    private readonly Action _refreshBackdrop;
    private string _language = GameText.Current.Language;

    public SettingsEffects(UiSettingsStore store, UiScaleState ui, GameAudio? audio, Action refreshBackdrop)
    {
        _store = store;
        _ui = ui;
        _audio = audio;
        _refreshBackdrop = refreshBackdrop;
        _store.Changed += this.Apply;
    }

    public void Dispose() => _store.Changed -= this.Apply;

    private void Apply(IPlayerFileGroup changed)
    {
        switch (changed)
        {
            case AudioSettings audio:
                _audio?.Apply(audio);
                break;
            case DisplaySettings display:
                _ui.Choice = display.UiScaleChoice;
                _refreshBackdrop();
                break;
            case KeySettings keys:
                GameText.UseKeys(keys.Bindings);
                break;
            case GeneralSettings when !string.Equals(_language, GameText.Current.Language, StringComparison.Ordinal):
                _language = GameText.Current.Language;
                _ui.ResetFonts();
                break;
            default:
                break;
        }
    }
}
