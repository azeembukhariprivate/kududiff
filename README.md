<p align="center">
  <img src="docs/logo-512.png" alt="KUDUDIFF logo" width="128">
</p>

<h1 align="center">KUDUDIFF</h1>

<p align="center">Compare two text or code files, or two folders, on Windows: see exactly what changed, copy changes across, and save. Free and open source.</p>

<p align="center">
  <a href="https://github.com/azeembukhariprivate/kududiff/releases/latest/download/KUDUDIFF-setup.exe"><img src="https://img.shields.io/badge/Download-KUDUDIFF%20for%20Windows-7c3aed?style=for-the-badge" alt="Download KUDUDIFF for Windows"></a>
  <br>
  <sub>The installer for Windows 10 and 11, always the latest version · <a href="https://github.com/azeembukhariprivate/kududiff/releases/latest">portable zip and what's new</a></sub>
</p>

<p align="center">
  <img src="docs/screenshot-1.png" alt="KUDUDIFF comparing two code files side by side, with the changes marked and joined by lines" width="820">
  <br><br>
  <img src="docs/screenshot-2.png" alt="KUDUDIFF in its dark look" width="820">
</p>

---

## Features

- **Side by side**: both files with line numbers, the added, removed and changed lines coloured, and bands between the two sides joining each change on the left to where it is on the right. Both sides scroll together, keeping matching lines level.
- **The words or characters that changed** are marked inside changed lines, not just the whole line.
- **Moved code**: blocks of three or more lines that moved elsewhere in the file are shown as moved, not as removed here and added there.
- **Go through the changes** with Previous and Next (Alt+Up and Alt+Down, or F7), or click anywhere on the map of all changes beside the scrollbar. The status bar says which change you're on.
- **Edit both sides**: type in either file, or copy a change across with the arrows between the two sides (Alt+Left and Alt+Right). Undo and redo work as in any editor, and the comparison updates as you type.
- **Save safely**: saving keeps the previous version as `name.bak` (can be turned off in Settings), keeps the file's own encoding and line endings, writes to a temporary file first so a failed save never leaves half a file, and warns when another program changed the file since it was opened.
- **Ignore what doesn't matter**:
  - spaces: at line ends, the amount of spaces, or all of them
  - upper and lower case
  - blank lines
  - Windows (CRLF) or Unix (LF) line endings
  - your own patterns (regular expressions), such as dates, version numbers or comments
- **Two ways to compare**: the standard method (Myers, as in diff and git) or **patience**, which keeps functions and blocks together in code.
- **Compare two folders**: one list of every file and folder from both sides, each marked the same, different, or only on the left or right. Files with the same name are compared by what's inside them. Hide what's the same, go from one difference to the next, and double-click a changed file to see it side by side. Copy a file or a whole folder to the other side with the arrows: KUDUDIFF asks before replacing anything, keeps the old file as `name.bak`, and never deletes. `.git`, `node_modules`, `bin`, `obj`, `Thumbs.db` and `desktop.ini` are left out unless you ask (change the list in Settings), and the comparison can be saved as a web page report.
- **Merge three files**: when two people (or two PCs) changed copies of the same file, *Merge* puts them together using the original they both started from. Changes made in only one copy are taken by themselves; where both copies changed the same lines differently, you see both and choose: yours, theirs, both (in either order), the original, or lines you write yourself. Save the result as a new file, or over yours (keeping `name.bak`). Conflicts you haven't decided yet are saved with the usual marks (`<<<<<<<` and `>>>>>>>`), so you can finish later. Version control tools can use it too: `KUDUDIFF.exe --merge original yours theirs --output result` (Git: `git config --global mergetool.kududiff.cmd 'KUDUDIFF.exe --merge "$BASE" "$LOCAL" "$REMOTE" --output "$MERGED"'`, with `mergetool.kududiff.trustExitCode true`).
- **Word, Excel, PowerPoint and PDF files, as text**: `.docx`, `.xlsx`, `.pptx`, `.pdf` and the free office suites' `.odt`, `.ods` and `.odp` are compared by their words. Word documents show their text and tables, then headers, footers and footnotes (tracked changes as if accepted, comments left out); Excel shows each sheet row by row (`A5  Rice | 42 | 3.50`), with an option to compare formulas too; PowerPoint shows each slide and its speaker notes; PDF shows each page. They can be looked at, not changed: nothing is ever written into them. A scanned PDF with no text in it, and the older `.doc`, `.xls` and `.ppt` files, are said so plainly.
- **Export** the differences as a **patch** (a unified diff for `patch` or `git apply`) or a **web page report** with both files side by side and the changes coloured, to read in any browser or send to someone.
- **Syntax colouring** for C#, C and C++, Java, JavaScript and TypeScript, Python, PowerShell, SQL, HTML, CSS, XML, JSON, YAML, Markdown, INI, PHP, batch files and Bash, in light and dark.
- **Every kind of text file**: UTF-8 (with or without BOM), UTF-16, UTF-32 and Windows code pages are recognised, and files of up to 200 MB open quickly.
- **In your language**: English, Malayalam (മലയാളം), Hindi (हिन्दी), Tamil (தமிழ்), Spanish, French, German and Arabic (with the windows mirrored for right-to-left). KUDUDIFF starts in the same language as Windows when it has it; choose another in Settings.
- **For scripts**: `kududiff --compare` compares two files or folders without a window and says by its exit code whether they differ (see [Command line](#command-line-for-scripts)).
- **Open files your way**: drop files on either side (or two at once), use Open, pick a recent comparison, or right-click in File Explorer → *Compare with KUDUDIFF* (optional, chosen when installing or in Settings). Select two files (or two folders) and right-click, or pick one now and the second one later.
- Light and dark themes, following Windows. Text size, word wrap and showing spaces and tabs can be changed in Settings.

## Download

**[Download the installer](https://github.com/azeembukhariprivate/kududiff/releases/latest/download/KUDUDIFF-setup.exe)** (`KUDUDIFF-setup.exe`, always the latest version), or get any of these from the [Releases page](https://github.com/azeembukhariprivate/kududiff/releases/latest):

- `KUDUDIFF-x.y.z-setup.exe` installs KUDUDIFF for your Windows account (no administrator rights needed to install).
- `KUDUDIFF-x.y.z-portable.zip` runs without installing: unzip it anywhere (a USB stick, say) and open `KUDUDIFF.exe`. It keeps its settings and everything it saves in a `Data` folder next to it, so nothing is left on the PC. The first time, it brings along the settings and files KUDUDIFF already has on that PC. (Delete `KUDUDIFF.portable` to have it use Windows' usual places instead.)

Requires Windows 10 or 11 (the .NET Framework 4.8 it uses is already part of Windows).

You can also start it from a command line: `KUDUDIFF.exe left.txt right.txt`.

## Command line, for scripts

`KUDUDIFF.com`, next to `KUDUDIFF.exe`, runs commands without opening a window, prints what it finds and ends with an
exit code, so it works in batch files, PowerShell scripts and scheduled tasks. In a console, typing `kududiff` in its
folder finds it first (installed: `"%LOCALAPPDATA%\Programs\KUDUDIFF\kududiff"`).

```
kududiff --compare old.txt new.txt                 prints the changes as a patch
kududiff --compare old.txt new.txt --brief         only "2 changes: 3 lines added, 1 removed."
kududiff --compare C:\Site D:\Backup\Site          each file that differs or is only on one side
kududiff --compare a.docx b.docx --report r.html   also saves the side-by-side web page
kududiff --help                                    every option
```

Options: `--report <file.html>`, `--patch <file.diff>`, `--brief`, `--whitespace compare|ends|amount|all`,
`--ignore-case`, `--ignore-blank-lines`, `--ignore <pattern>` and, for folders, `--include-usual`. The exit code is 0
when they are the same, 1 when they differ, 2 when the command line was wrong and 3 when they couldn't be compared (a
missing file, say). What it prints is in English, whatever language KUDUDIFF is in, so scripts can read it.

## Privacy

KUDUDIFF works on your computer only. Files are changed only when you save them. The only network request it makes is an optional check for a newer version on GitHub, which can be turned off in Settings.

## Build from source

You need the [.NET SDK](https://dotnet.microsoft.com/download) (8 or later). The screens are built in C# and the themes are loaded at startup, so the project builds with `dotnet` on any operating system; the app itself runs on Windows.

```
dotnet run --project tests/KUDUDIFF.Tests
dotnet build src/KUDUDIFF/KUDUDIFF.csproj -c Release -o out/KUDUDIFF
out\KUDUDIFF\KUDUDIFF.exe --self-test
```

The tests check both comparison methods against a brute-force answer on hundreds of random files, the ignore options, changed words, moved code, line positions for scrolling, patches (applied with GNU `patch` when it's installed), reports, encodings, saving with a backup, copying changes, and big files. `--self-test` opens real comparison windows and uses them: going through changes, copying changes across and undoing, saving with a `.bak`, every option, exporting, other encodings, a 60,000-line file, swapping and reloading, the right-click menu, two starts of the app handing their files to one comparison, every language's colours, and every window in both themes; it writes `self-test.log` and exits. To build the installer, install [Inno Setup 6](https://jrsoftware.org/isinfo.php) and compile `installer/KUDUDIFF.iss`.

### Shared code

Some files (the look, dialogs, the update check, administrator helpers) are shared by the KUDU apps and come from
[kudu-common](https://github.com/azeembukhariprivate/kudu-common); each starts with a comment saying so, and `.kudu-common`
lists them. You don't need kudu-common to build this app, but change those files there, not here: the build checks that
they match.

## Publishing a new version

1. Change `<Version>` in `src/KUDUDIFF/KUDUDIFF.csproj` (and `MyAppVersion` in `installer/KUDUDIFF.iss`).
2. Commit and push to `main`.
3. GitHub Actions tests and builds the app. When no release exists yet for that version, it creates the `v` tag and publishes the installer and portable zip on the Releases page. Pushes that keep the same version only build.

## License

[MIT](LICENSE). See [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

The names and logos aren't part of the licence: a changed copy needs a name and logo of its own. See [TRADEMARKS.md](TRADEMARKS.md).
