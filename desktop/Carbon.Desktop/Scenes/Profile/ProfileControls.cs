// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Ui.Menu.Forms.Character;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes.Profile;

/// <summary>The buttons of the profile and where the keys are among its stops.</summary>
internal sealed class ProfileControls
{
    private readonly ProfileName _name;
    private readonly LookRows _rows;
    private readonly LookRowControls _rowControls;
    private readonly MenuButtonRing<ProfileStop> _ring;

    private readonly string _saveKey;

    public ProfileControls(ProfileName name, LookRows rows, LookRowControls rowControls, CharacterStagePreview stage, IUiSoundSink? sounds, string saveKey)
    {
        _saveKey = saveKey;
        _name = name;
        _rows = rows;
        _rowControls = rowControls;
        List<MenuStop<ProfileStop>> stops = [new(ProfileStop.Name, Show: focused => _name.Field.IsFocused = focused)];
        for (int i = 0; i < LookRows.Capacity; i++)
        {
            int row = i;
            stops.Add(new(ProfileStop.Race + row, Show: focused => _rowControls.Mark(row, focused), Available: () => row < _rows.Count));
        }

        stops.Add(new(ProfileStop.TurnLeft, stage.TurnLeftButton));
        stops.Add(new(ProfileStop.TurnRight, stage.TurnRightButton));
        stops.Add(new(ProfileStop.Randomize, this.Randomize));
        stops.Add(new(ProfileStop.Save, this.Save));
        stops.Add(new(ProfileStop.Cancel, this.Cancel));
        _ring = new MenuButtonRing<ProfileStop>(sounds, [.. stops]);
    }

    public MenuButton Randomize { get; } = new(GameText.Get("character.randomize"), MenuButtonStyle.Secondary);

    public MenuButton Save { get; } = new(string.Empty, MenuButtonStyle.Primary);

    public MenuButton Cancel { get; } = new(GameText.Get("profile.cancel"), MenuButtonStyle.Secondary);

    /// <summary>Words the buttons in the language of the screen.</summary>
    public void RefreshLabels()
    {
        this.Randomize.Text = GameText.Get("character.randomize");
        this.Save.Text = GameText.Get(_saveKey);
        this.Cancel.Text = GameText.Get("profile.cancel");
    }

    /// <summary>Takes the pointer on Cancel ahead of everything else and returns whether it was clicked.</summary>
    public bool ClickCancel(in MenuFrame frame) => _ring.Click(ProfileStop.Cancel, in frame);

    /// <summary>
    /// Moves the focus by Tab or by a click on the name, and steps the focused row by Left and Right. The mark moves
    /// only with those, so nothing is marked as the screen opens.
    /// </summary>
    public void Move(in KeyboardSnapshot keys, bool backwards, bool nameClicked)
    {
        if (keys.IsKeyPressed(Key.Tab))
        {
            _ring.Move(backwards);
            _ring.Show();
        }

        if (nameClicked)
        {
            this.FocusName();
        }

        if (_ring.Current is >= ProfileStop.Race and <= ProfileStop.Option3)
        {
            int row = _ring.Current - ProfileStop.Race;
            int step = keys.IsKeyPressed(Key.Left) ? -1 : (keys.IsKeyPressed(Key.Right) ? 1 : 0);
            if (step != 0 && _rows.Choices(row) > 1)
            {
                _rows.Step(row, step);
            }
        }
    }

    /// <summary>Puts the focus on the name, so its field takes the typing and no button is pressed by it.</summary>
    public void FocusName()
    {
        _ring.Current = ProfileStop.Name;
        _ring.Show();
    }

    /// <summary>Updates the buttons and returns the one clicked or pressed by Enter or Space.</summary>
    public ProfileStop? Update(in MenuFrame frame) => _ring.Update(in frame, frame.Activate);
}
