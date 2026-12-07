# KUDUDIFF

Compare two text or code files side by side (Meld-like): changes, copy across, save with .bak, patch/HTML export; and two folders.
Part of the KUDU family of free, open-source (MIT) Windows apps by Azeem Bukhari.

## Working with Azeem (the owner)

- **Branches:** work on `main` and push to `main`. Ask before creating any other branch.
- **New features:** first say what you understood, and ask your doubts and suggestions, one question at a time.
  Only start building when Azeem says "build".
- **Look:** keep the app's current look. No redesigns unless asked.
- **About window credit:** "Made by Azeem, with Claude and ♥" (the heart in the accent colour). Keep it.
- **Commits:** author `Azeem Bukhari <12558389+azeembukhariprivate@users.noreply.github.com>`. Clear messages that say
  what changed and why. Don't put AI model names or versions in commits, code or docs.
- **Words:** the app's text, README and release notes use plain everyday words, not technical jargon.
- **Before pushing:** build and run the tests locally, and re-read the diff. After pushing, watch the GitHub Actions
  build until it's green; fix failures, never skip or disable a test to get green.

## How the app is built

- .NET Framework 4.8 WPF app. The screens are built in C# (no XAML compiler); the themes (`Themes/Light.xaml`,
  `Dark.xaml`, `Styles.xaml`) are XAML loaded at startup as embedded resources, using resource keys such as `Accent`,
  `Text`, `SurfaceBg`. Use the helpers in `Controls/Ui.cs` and existing keys rather than hard-coded colours.
- It builds with the plain .NET SDK on any OS (Microsoft.NETFramework.ReferenceAssemblies); it runs on Windows 10/11.
- Logic that doesn't need Windows lives in `Core/` and is tested by `tests/KUDUDIFF.Tests` (a .NET 8 console program).
- `KUDUDIFF.exe --self-test` drives the real app on Windows (GitHub Actions runs it, keeping screenshots of every window as
  a build download). Add a self-test step for new screens and features.
- Settings live in `HKEY_CURRENT_USER\Software\KUDUDIFF`; a portable copy (1.7: `KUDUDIFF.portable` next to the exe, put
  in the portable zip by the workflow) keeps them in `Data\settings.txt` and its files in `Data\` (shared
  `Core/Portable.cs`: `SettingsStore`, `Portable.Place`; its first start brings this PC's settings and files, leaving
  out `AppInfo.PortableLeaveOut`: nothing). The Inno Setup installer (`installer/KUDUDIFF.iss`) installs per user,
  without administrator rights.

```
dotnet run --project tests/KUDUDIFF.Tests -c Release
dotnet build src/KUDUDIFF/KUDUDIFF.csproj -c Release -o out/KUDUDIFF
out\KUDUDIFF\KUDUDIFF.exe --self-test        (Windows only)
```

## Shared code (kudu-common)

The files listed in `.kudu-common` (the look and controls in `Controls/`, `Core/Admin.cs`, `AppInfo.cs`, `Args.cs`,
`ThemeManager.cs`, `Unelevated.cs`, `UpdateChecker.cs`, `Views/Dialogs.cs`, `Views/Screenshots.cs`, ...) are copied from
[kudu-common](https://github.com/azeembukhariprivate/kudu-common) and start with a comment saying so.
**Don't edit them here**: change them in kudu-common, then run `python sync.py ../kududiff` there and commit both repos.
The build fails when a copy differs from kudu-common. App-specific details go in `Core/AppDetails.cs`.

## Releasing

1. Raise `<Version>` in `src/KUDUDIFF/KUDUDIFF.csproj` (and `MyAppVersion` in `installer/KUDUDIFF.iss`).
2. Commit and push to `main`.
3. GitHub Actions (`.github/workflows/build.yml`, Windows) tests and builds the app. When no release exists yet for that
   version it creates the `v` tag and publishes the installer and portable zip on the Releases page, plus a copy named
   `KUDUDIFF-setup.exe` that the README's download button links to (`releases/latest/download/KUDUDIFF-setup.exe`).
   Pushes that keep the same version only build.

## Notes

- The editor is AvalonEdit (MIT, listed in THIRD-PARTY-NOTICES.txt). Syntax colours: `Views/Syntax.cs`; own
  definitions in `Highlighting/*.xshd`.
- The comparison engine (`Core/Lcs.cs`, `Core/Comparison.cs`, `Core/Export.cs`) is the app's own code and is tested
  against brute force; keep it that way.
- Scope agreed for v1: two files only, text and code only, no folder compare, no 3-way merge, no Git features (folders came in
  1.2, Word/Excel/PowerPoint/PDF as text in 1.3, three-way merge in 1.5; still no Git features of its own).
- Folders (1.2): `Core/FolderCompare.cs` (`FolderComparison.Run`: both trees matched by name, upper and lower case
  ignored; files of the same size read byte by byte; links to folders not followed; the usual names in
  `FolderOptions.UsualLeaveOut` left out unless `ShowLeftOut`; a folder and one inside it are refused) and `FolderCopy`
  (`Plan`: only files that differ or are missing on the other side; `Run`: the old file kept as .bak when
  `Settings.KeepBackup`, the new one written under a temporary name first; nothing is ever deleted). `Core/FolderReport.cs`
  is the web page. `Views/FolderWindow.cs` is the window (rows from a template, `FolderRow`); `App.ShowFolderWindow` opens
  it, and two folders on the command line, dropped on the file window or picked from the right-click menu (also on
  folders, `Directory\shell`) go there.
- Word, Excel, PowerPoint and PDF as text (1.3): `Core/DocumentText.cs` reads .docx/.xlsx/.pptx and .odt/.ods/.odp from
  their XML (only .xml/.rels parts, each up to 64 MB and 256 MB in all; no DTDs), `Core/PdfText.cs` uses PdfPig
  (Apache-2.0). `TextFile.Read` gives them as a `TextFile` with `IsDocument`: look only (read-only editors, no copy
  arrows into them, never saved; `TextFile.Save` refuses). `Settings.CompareFormulas` (`DocumentText.ShowFormulas`)
  adds formulas. `Core/SampleDocuments.cs` makes real files for the tests and the self-test. Both reader files carry
  "lang.py: only Lang.T texts", so kudu-common's `tools/lang.py` lists only their `Lang.T`/`Shown` texts.
- Other languages (1.1): the shared `Lang`/`LangUi` (kudu-common) put each window into the chosen language as it's shown;
  the texts are in `src/KUDUDIFF/Lang/<code>.txt` (made and checked with kudu-common's `tools/lang.py`). Texts put
  together from pieces (the summary line, the options tooltip) call `Lang.T` on each piece. When adding or changing a
  text, add it to every language file (`tools/lang.py check ../kududiff` says what's missing).
- Three-way merge (1.5): `Core/Merge.cs` (`Merge3.Run`: the original matched with yours and with theirs by `Lcs.Match`;
  a line the same in all three where each copy is goes in a Same part, the rest up to the next such line is one side's
  change (taken), the same change (taken once) or a conflict (lines both put at its start or end taken out of it, as Git
  does); a change right next to the other side's is a conflict; `MergeResult.Text` writes undecided conflicts with Git's
  marks, in yours' line breaks). Tested by hand-made cases and 400 made-up files changed in different places on each side.
  `Views/MergeWindow.cs`: the three files, a card per part (conflicts with Use yours/theirs/both/the original/Write it
  yourself), Save as / Save over yours (.bak) / Save to the `--output` file. `--merge original yours theirs --output
  result` runs in its own copy (no handover, so a version control tool waits for it) and exits 0 only when saved there
  with every conflict decided (`MergeWindow.Finished`).
- Command line for scripts (1.6): `Core/Commands.cs` (`--compare a b`: files print a summary and the patch, folders each
  difference as "different/only-left/only-right/unreadable  path"; `--report`, `--patch`, `--brief`, the ignore options;
  exit 0 same, 1 different, 2 wrong command line, 3 couldn't) on the shared `ScriptArgs`/`ScriptOutput` (kudu-common's
  `Core/Scripting.cs`). `Program.Main` runs it before anything else, so no window and no hand-over. `cli/` is
  kudu-common's console helper, built in the workflow as `KUDUDIFF.com` (it runs the .exe, waits, passes its output and
  exit code on); the workflow tries it from PowerShell and a batch file. Output stays in English.
