# Captures of prompt 240

Each scene in English (`_en`) and Vietnamese (`_vi`), at 1280x720. Take them again with
`tools/screenshots/capture.sh --lang <code> <out_dir> '^(codex_boss|codex_recipe|trade_scrolls|chest_sealed)$'`.

| File | What it shows | What is staged |
| :--- | :--- | :--- |
| `codex_boss` | A boss with twelve drops: all of them, its own piece and the trophy first | The hunt and the seen drops are sent to the client by the capture tool |
| `codex_recipe` | An item of ten materials: nine rows and the scroll bar to the tenth | The same |
| `trade_scrolls` | A merchant that takes Diamonds with a cart the hero cannot pay | The stock is put in the client; nothing is asked of the server |
| `chest_sealed` | What a sealed crypt chest says | The notice alone is raised; no crypt stands there |

The captures were taken before the last merges of `master`.
