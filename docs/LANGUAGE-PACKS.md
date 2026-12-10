# Language packs

The texts in the program are German. A language pack is a JSON file that maps each German text to its translation. English ships with the program; any other language can be added **without programming**.

## Quick start

1. Start the program and open *Tools › Settings › Language*.
2. Click **Export template**. You get a file with all known texts and empty translations.
3. Fill in the translations and save the file as `xx.lang.json` (`xx` = language code, e.g. `fr`, `it`, `nl`).
4. Click **Open folder** and put the file there.
5. Restart the program and choose the new language in the settings.

## Format

```json
{
  "Sprache": "Français",
  "Code": "fr",
  "Autor": "Your name",
  "Version": "1.8.0",
  "Texte": {
    "Starten": "Démarrer",
    "Quelle und Ziel getauscht.": "Source et destination inversées.",
    ">>> Dauer: {0}": ">>> Durée : {0}"
  }
}
```

| Field | Meaning |
| --- | --- |
| `Sprache` | name shown in the language list |
| `Code` | language code (e.g. `fr`); also used for weekday and month names in reports |
| `Autor`, `Version` | information only |
| `Texte` | left the German text exactly as in the program, right the translation |

## Rules

- **Placeholders** `{0}`, `{1}` … stand for inserted values (numbers, paths, names). They must be kept, but may change their position.
- **`&`** marks the keyboard shortcut letter in menus and buttons (`&Datei` → `&File`). Choose a letter that is not used twice in the same menu.
- **`…`** at the end of a menu item means "a window follows" – keep it.
- Line breaks (`\n`) should stay where they are.
- Anything missing or left empty simply stays German, so an incomplete pack is usable.
- Not translated: the setup, the original lines of `robocopy` and Windows (they appear in the language of the operating system).

## Where the program looks for packs

1. built into the program (`src/Sprachen/*.lang.json`),
2. the folder `Sprachen` next to `HPC-CopySync.exe`,
3. the folder `Sprachen` in the data folder (`%APPDATA%\HPC CopySync\Sprachen`, in portable mode `Daten\Sprachen`).

A file with the same `Code` replaces a built-in pack – handy for trying out corrections to the English texts.

## Contributing a language

Send your file as a pull request to `src/Sprachen/` or attach it to an issue. To have it built into the program it also needs one line in `src/RobocopyUI.csproj` (`EmbeddedResource`); the maintainers will gladly do that for you.

The help (`docs/de/Hilfe.md`, `docs/en/Help.md`) is separate from the language packs. The program shows the English help for every language other than German.
