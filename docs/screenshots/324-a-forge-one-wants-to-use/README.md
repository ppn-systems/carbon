# A forge one wants to use, part 1 (prompt 324)

Taken with `tools/screenshots/capture.sh` under Xvfb with Mesa, in Vietnamese at 1280x720 unless the name says otherwise. In a `before_after_*` picture the old window is on the left.

| Picture | What it shows |
| :--- | :--- |
| `before_after_forge_charge.jpg`, `_success`, `_downgrade`, `_destroyed` | The Enhance tab while the hammer works and after it |
| `before_after_enchant_panel.jpg` | The Enchant tab |
| `before_after_gems_tab.jpg` | The Gems tab |
| `new_states.jpg` | No gear to forge, and gems to combine |
| `strip_success.jpg`, `strip_break.jpg` | Six frames of a success and of a break |
| `english.jpg`, `small_960x540.jpg` | The same windows in English and at 960x540 |

## Frame figures

Software OpenGL on four cores, three alternating runs of master at `12c5b0d6` and of this branch, 120-frame windows. Draw calls are the same: 15 on the Enhance tab, 14 on the other two. Median CPU times of the two differ by less than one run differs from the next (20 to 27 ms), so a limit of 0.3 ms cannot be judged on this machine.
