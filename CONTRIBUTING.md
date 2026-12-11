# Contributing

Thank you for your interest in HPC Copy&Sync. Bug reports, ideas, translations and code are all welcome.

*Deutsch ist ebenso willkommen wie Englisch – schreiben Sie in der Sprache, die Ihnen leichter fällt.*

## Reporting a bug

Please open an issue and include:

1. the program version (*Help › About*) and your Windows version,
2. what you did, what you expected and what happened instead,
3. the relevant lines from the output (*Tools › Save output …*) – **remove names, paths and server names you do not want to publish**,
4. for copy problems: the robocopy command shown in the "Robocopy command" tile.
5. if nothing obvious went wrong: the lines from *Help › Open diagnostic log* around the time of the problem.

Security problems: please do not open a public issue; use GitHub's private vulnerability reporting ("Security" tab of the repository).

## Suggesting a feature

Open an issue and describe the situation you want to solve, not only the solution. A short example ("I copy from a NAS every night and …") helps a lot.

## Translations

You do not need to program. A language pack is a single JSON file; see [docs/LANGUAGE-PACKS.md](docs/LANGUAGE-PACKS.md). Send it as a pull request (`src/Sprachen/xx.lang.json`) or attach it to an issue.

## Code

- Build instructions: [docs/BUILD.md](docs/BUILD.md).
- Run the automated tests before a pull request: `tools/run_tests.sh` (see [docs/BUILD.md](docs/BUILD.md#testing)). Changes to the robocopy output parsing, the progress display or anything that deletes need a test.
- The program is plain C# / Windows Forms for .NET Framework 4.8 **without external packages**. Please keep it that way: one `.exe`, nothing to install.
- Texts in the source code are German; every new text needs an entry in `src/Sprachen/en.lang.json`.
- `src/Theme.cs` and `src/Dialogs.cs` are shared with the setup. They must not use classes from other source files.
- Changes to the help go into `docs/de/Hilfe.md` and `docs/en/Help.md`; then run `python3 tools/build_help.py`.
- Keep pull requests small and focused, and describe how you tested the change (which Windows version, local or network paths).
- Anything that deletes or overwrites files needs special care: test with a test run and with copies of your data.

By contributing you agree that your contribution is released under the license of this project ([GPL-3.0](LICENSE), see [NOTICE.md](NOTICE.md)), and you confirm that you have the right to submit it.
