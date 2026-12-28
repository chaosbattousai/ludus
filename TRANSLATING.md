# Translating Ludus

Each language is one JSON file with all the texts. You do not need to know how to program, or to compile anything, to make one and use it.

## Make your translation

1. Download [en.json](src/Ludus.Data/Localization/en.json).
2. Rename it with the code of your language: `fr.json` for French, `pt-BR.json` for Brazilian Portuguese.
3. Open it with a text editor and translate the text on the right of each line. Leave the key on the left as it is:

   ```json
   "common.save": "Enregistrer",
   ```

4. In `language.name`, write the name of the language in that language: `Français`.
5. In `language.steam`, write the name that Steam uses for the language, such as `french` or `brazilian`. The list is in <https://partner.steamgames.com/doc/store/localization/languages>.
6. Save it as UTF-8.

## Try it

1. Put the file in `%LOCALAPPDATA%\Ludus\languages`. Create the folder if it does not exist.
2. Close Ludus and open it again. It reads the files only when it starts.
3. Right-click the bar, **Settings**, **General**, **Language**, choose yours and press **Save**.

If your language is not in the list, the file has an error, such as a missing comma or quote. `%LOCALAPPDATA%\Ludus\app.log` says which file and which line.

## Keep in mind

- **Keep `{0}`, `{1}` and `{2}`.** Ludus puts a name or a number there. You can move them: `Delete {0}?` may be `{0} löschen?`.
- **Keep it short.** Buttons have room for one or two words.
- `time.short_months` has the twelve short names of the months, from January, and `time.short_days` the seven of the days, from Sunday, with a space between them.
- A text that you leave out is shown in English.
- `NSFW`, `PIN`, the names of the meters and those of the stores are not translated. The date follows the format of Windows.
- To change only some texts of a language that Ludus already has, make a file with its code and only those lines.

## Share it

Send a pull request that adds your file to `src/Ludus.Data/Localization`. Nothing else has to change. If you do not use Git, attach the file to an [issue](../../issues).

A language that comes with Ludus must be complete: `dotnet test` says which texts are missing.
