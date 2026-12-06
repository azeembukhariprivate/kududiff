// KUDUDIFF's commands for scripts (no window): compare two files or two folders, print the differences, and end with
// 0 when they're the same and 1 when they differ. What this writes stays in English. lang.py: only Lang.T texts
using System;
using System.IO;
using System.Linq;
using System.Text;

namespace Kududiff.Core
{
    public static class Commands
    {
        /// <summary>What --help shows.</summary>
        public const string HelpText =
@"Commands for scripts (they open no window):

  kududiff --compare <left> <right> [options]
      Compares two files (text, code, Word, Excel, PowerPoint, PDF) or two folders.
      Two files: prints the changes as a patch (unified diff).
      Two folders: prints each file that differs, is only on one side or couldn't be read.
      Exit code 0 when they are the same, 1 when they differ.

      --report <file.html>     also save the comparison as a web page
      --patch <file.diff>      two files: save the patch to a file instead of printing it
      --brief                  print only the summary line
      --whitespace <how>       compare (the usual), ends, amount or all: which spaces don't count
      --ignore-case            upper and lower case count the same
      --ignore-blank-lines     blank lines added or removed don't count
      --ignore <pattern>       leave out what this regular expression matches (for example times)
      --include-usual          folders: don't leave out .git, node_modules, bin, obj...

  kududiff <left> <right>                       open the comparison in a window
  kududiff --merge <original> <yours> <theirs> --output <result>
      three-way merge in a window; exit code 0 when saved with every conflict decided

  kududiff --help | --version";

        /// <summary>True when the command line asks for a script command rather than a window.</summary>
        public static bool IsScript(string[] args)
        {
            var first = args.FirstOrDefault(a => a.StartsWith("--", StringComparison.Ordinal))?.ToLowerInvariant();
            return first == "--compare" || first == "--help" || first == "--version" || args.Any(a => a == "-h" || a == "/?");
        }

        /// <summary>Runs a script command and returns its exit code.</summary>
        public static int Run(string[] args) => ScriptOutput.Run(() =>
        {
            if (args.Any(a => a == "-h" || a == "/?")) return ScriptOutput.Help(HelpText);
            var cmd = ScriptArgs.Parse(args, "brief", "ignore-case", "ignore-blank-lines", "include-usual");
            switch (cmd.Command)
            {
                case "help": return ScriptOutput.Help(HelpText);
                case "version":
                    ScriptOutput.Line($"{AppInfo.Name} {AppInfo.VersionText}");
                    return ScriptExit.Done;
                case "compare": return Compare(cmd);
                default: throw new ScriptUsageException($"Unknown command --{cmd.Command}.");
            }
        });

        /// <summary>--compare: two files or two folders.</summary>
        private static int Compare(ScriptArgs cmd)
        {
            var paths = cmd.Expect(2, "two files or two folders");
            var left = Path.GetFullPath(paths[0]);
            var right = Path.GetFullPath(paths[1]);
            var report = Full(cmd.Value("report"));
            var patch = Full(cmd.Value("patch"));
            var brief = cmd.Has("brief");
            var options = new CompareOptions
            {
                Whitespace = Whitespace(cmd.Choice("whitespace", "compare", "compare", "ends", "amount", "all")),
                IgnoreCase = cmd.Has("ignore-case"),
                IgnoreBlankLines = cmd.Has("ignore-blank-lines")
            };
            var ignore = cmd.Value("ignore");
            if (ignore != null)
            {
                var bad = CompareOptions.BadPatterns(new[] { ignore });
                if (bad.Count > 0) throw new ScriptUsageException("--ignore isn't a valid pattern: " + bad[0]);
                options.IgnorePatterns.Add(ignore);
            }
            var usual = cmd.Has("include-usual");
            cmd.NothingElse();
            foreach (var output in new[] { report, patch })
                if (output != null && (Same(output, left) || Same(output, right)))
                    throw new ScriptUsageException("The report or patch can't be saved over a file being compared.");

            if (Directory.Exists(left) && Directory.Exists(right))
            {
                if (patch != null) throw new ScriptUsageException("--patch is for two files; folders can be saved with --report.");
                return CompareFolders(left, right, usual, brief, report);
            }
            if (Directory.Exists(left) || Directory.Exists(right))
                throw new ScriptUsageException("Give two files or two folders, not one of each.");
            foreach (var p in new[] { left, right })
                if (!File.Exists(p)) throw new FileNotFoundException("The file wasn't found: " + p, p);
            return CompareFiles(left, right, options, brief, report, patch);
        }

        /// <summary>Two files: the summary, then the patch (unless --brief or --patch).</summary>
        private static int CompareFiles(string left, string right, CompareOptions options, bool brief, string report, string patch)
        {
            var a = TextFile.Read(left);
            var b = TextFile.Read(right);
            var cmp = Comparison.Run(a.Text, b.Text, options);
            var leftName = Path.GetFileName(left);
            var rightName = Path.GetFileName(right);
            if (string.Equals(leftName, rightName, StringComparison.OrdinalIgnoreCase))
            {
                leftName = left;
                rightName = right;
            }

            if (report != null) Save(report, Export.Html(cmp, leftName, rightName, DateTime.Now));
            var differs = !cmp.Identical;
            // The patch always compares exactly (ignored differences would make one that can't be applied), so it is
            // only made when the comparison asked for found changes.
            var text = differs ? Export.Patch(a.Text, b.Text, left, right, options.Algorithm) : string.Empty;
            if (patch != null) Save(patch, text);

            if (!differs) ScriptOutput.Line("The files are the same.");
            else ScriptOutput.Line($"{Plural(cmp.ChangeCount, "change")}: {Plural(cmp.LinesAdded, "line")} added, {cmp.LinesRemoved} removed.");
            if (differs && !brief && patch == null && text.Length > 0)
                foreach (var line in text.TrimEnd('\n').Split('\n')) ScriptOutput.Line(line.TrimEnd('\r'));
            if (report != null) ScriptOutput.Line("Report saved: " + report);
            if (patch != null) ScriptOutput.Line("Patch saved: " + patch);
            return differs ? ScriptExit.Found : ScriptExit.Done;
        }

        /// <summary>Two folders: each file that isn't the same, with how it differs.</summary>
        private static int CompareFolders(string left, string right, bool includeUsual, bool brief, string report)
        {
            var options = new FolderOptions();
            if (includeUsual) options.LeaveOut.Clear();
            var cmp = FolderComparison.Run(left, right, options);
            if (report != null) Save(report, FolderReport.Html(cmp, true, DateTime.Now));
            if (!brief)
                foreach (var item in cmp.Root.Below().Where(i => !i.IsFolder && i.IsChange))
                    ScriptOutput.Line($"{Word(item.State),-11} {item.RelativePath}");
            ScriptOutput.Line(cmp.Identical
                ? $"The folders are the same ({Plural(cmp.Files, "file")})."
                : $"{Plural(cmp.Files, "file")}: {cmp.Same} the same, {cmp.Different} different, {cmp.OnlyLeft} only on the left, {cmp.OnlyRight} only on the right, {cmp.Unreadable} couldn't be read.");
            if (report != null) ScriptOutput.Line("Report saved: " + report);
            return cmp.Identical ? ScriptExit.Done : ScriptExit.Found;
        }

        /// <summary>A folder item's state as one word for scripts.</summary>
        public static string Word(FolderState state)
        {
            switch (state)
            {
                case FolderState.Same: return "same";
                case FolderState.Different: return "different";
                case FolderState.OnlyLeft: return "only-left";
                case FolderState.OnlyRight: return "only-right";
                default: return "unreadable";
            }
        }

        private static WhitespaceMode Whitespace(string word)
        {
            switch (word)
            {
                case "ends": return WhitespaceMode.Ends;
                case "amount": return WhitespaceMode.Amount;
                case "all": return WhitespaceMode.All;
                default: return WhitespaceMode.Compare;
            }
        }

        /// <summary>"1 change", "3 changes" (in English, for scripts).</summary>
        private static string Plural(int n, string word) => n + " " + word + (n == 1 ? "" : "s");

        private static string Full(string path) => path == null ? null : Path.GetFullPath(path);

        private static bool Same(string a, string b) => string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

        /// <summary>Saves a report or patch (UTF-8 without a mark).</summary>
        private static void Save(string path, string text)
        {
            var folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }
    }
}
