# Contributing

Issues and pull requests are welcome, in English or Portuguese.

## Build and test

You need Windows and the [.NET SDK](https://dotnet.microsoft.com/download) 8 or newer.

```
dotnet build -c Release
dotnet test -c Release
```

The program is written to `src/NumaDeck/bin/Release/net48/NumaDeck.exe`. A local build has updates and issue links turned off;
add `-p:GitHubRepository=owner/NumaDeck` to turn them on.

The installer needs [Inno Setup 6](https://jrsoftware.org/isdl.php): `build/installer.ps1 path\to\NumaDeck.exe 5.2.0` writes
`artifacts/NumaDeck-Setup.exe`.

`NumaDeck.exe /selftest` writes `selftest.txt` with how it reads your processors and cards. It changes nothing.

## Where things are

| Folder in `src/NumaDeck` | What it holds |
| --- | --- |
| `Core` | Entry point, start sequence and settings |
| `Engine` | Finds games, moves processes, rules, power plan |
| `Hardware` | Reads processors, memory, cards, drivers and processes |
| `Profiling` | Measures where each process really runs (ETW) |
| `Updates` | GitHub releases and the installed copy |
| `Storage` | Reads drives, installed programs and the places where files pile up |
| `Diagnostics` | Log and crash reports |
| `Photos` | Graphics card photos from Wikimedia Commons |
| `Localization` | Texts in other languages |
| `UI` | Window, map, dialogs and controls |

## Texts

Write the English text in the code, inside `T("...")`, and its translation in `Localization/pt-BR.json`. A test fails if one is missing.
If the same English text needs two translations, add a note that is never shown: `T("None|feminine")`.

To add a language, copy `pt-BR.json`, translate the values and add the language to `Localizer` and to the list in
`MainWindow.About.cs`.

## Ground rules for the code

- Never change a Windows core process.
- Everything the program changes on the PC must be undone on pause and on exit.
- Nothing goes to the internet beyond what the README lists.

## Publishing a version

1. Add a section for the version to `CHANGELOG.md` (it becomes the release notes) and the version in `Directory.Build.props`.
2. Push a tag such as `v5.1.0`, or create a release with that tag on the GitHub page. GitHub Actions builds, tests and adds the files.
   Programs already installed only offer the update once the files are there.
