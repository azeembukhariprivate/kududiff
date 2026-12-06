// The commands for scripts: reading the command line (the shared ScriptArgs), comparing files and folders with exit
// codes, saving reports and patches, and mistakes in the command line.
using System;
using System.IO;
using System.Linq;
using Kududiff.Core;

namespace Kududiff.Tests
{
    public static partial class Program
    {
        /// <summary>Runs a command as a script would: its exit code and what it wrote.</summary>
        private static (int Code, string Output) Script(params string[] args)
        {
            var output = new StringWriter();
            ScriptOutput.Capture = output;
            try
            {
                return (Commands.Run(args), output.ToString().Replace("\r\n", "\n"));
            }
            finally
            {
                ScriptOutput.Capture = null;
            }
        }

        /// <summary>The shared reading of command lines: command, values, switches, plain values and mistakes.</summary>
        private static void TestScriptArgs()
        {
            var a = ScriptArgs.Parse(new[] { "--Compare", "a b.txt", "c.txt", "--report", "r.html", "--brief", "--ignore=\\d+", "--", "--odd" }, "brief");
            Equal("compare", a.Command, "the command, in lower case");
            Equal("a b.txt|c.txt|--odd", string.Join("|", a.Plain), "plain values, and names after -- are plain");
            Equal("r.html", a.Value("report"), "a named value");
            Equal("\\d+", a.Value("ignore"), "--name=value");
            Check(a.Has("brief") && !a.Has("quiet"), "switches");
            a.NothingElse();

            var b = ScriptArgs.Parse(new[] { "--compare", "x", "--report", "--brief" }, "brief");
            Check(Throws<ScriptUsageException>(() => b.Value("report")), "a name with no value is a mistake");
            var c = ScriptArgs.Parse(new[] { "--compare", "x", "--reprot", "r.html" });
            c.Value("report");
            Check(Throws<ScriptUsageException>(c.NothingElse), "an unknown name is a mistake");
            var d = ScriptArgs.Parse(new[] { "--x", "--n", "12", "--w", "Ends" });
            Equal(12, d.Number("n", 0, 1, 20), "a number");
            Equal("ends", d.Choice("w", "compare", "compare", "ends"), "a choice, in its own case");
            Check(Throws<ScriptUsageException>(() => ScriptArgs.Parse(new[] { "--x", "--n", "30" }).Number("n", 0, 1, 20)), "a number out of range");
            Check(Throws<ScriptUsageException>(() => ScriptArgs.Parse(new[] { "--x", "--w", "odd" }).Choice("w", "a", "a", "b")), "an unknown choice");
        }

        private static bool Throws<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { return true; }
            return false;
        }

        /// <summary>Two files: 0 when the same, 1 with the patch when not; the options are used.</summary>
        private static void TestCompareFilesCommand()
        {
            var dir = MakeFolder("cmd", ("a.txt", "one\ntwo\nthree\n"), ("b.txt", "one\nTWO\nthree\nfour\n"), ("c.txt", "one\ntwo\nthree\n"),
                ("d.txt", "One\ntwo  \nthree\n"));
            string P(string n) => Path.Combine(dir, n);

            var same = Script("--compare", P("a.txt"), P("c.txt"));
            Equal(ScriptExit.Done, same.Code, "the same: 0");
            Check(same.Output.Contains("The files are the same."), "says so");

            var diff = Script("--compare", P("a.txt"), P("b.txt"));
            Equal(ScriptExit.Found, diff.Code, "different: 1");
            Check(diff.Output.StartsWith("2 changes: 2 lines added, 1 removed.\n"), "the summary first: " + diff.Output);
            Check(diff.Output.Contains("\n-two\n") && diff.Output.Contains("\n+TWO\n") && diff.Output.Contains("\n+four\n") && diff.Output.Contains("@@"), "then the patch");

            var brief = Script("--compare", P("a.txt"), P("b.txt"), "--brief");
            Check(!brief.Output.Contains("+TWO"), "--brief prints only the summary");

            Equal(ScriptExit.Found, Script("--compare", P("a.txt"), P("d.txt")).Code, "case and spaces differ");
            Equal(ScriptExit.Done, Script("--compare", P("a.txt"), P("d.txt"), "--ignore-case", "--whitespace", "ends").Code, "unless they don't count");

            var patch = Path.Combine(dir, "out", "changes.diff");
            var report = Path.Combine(dir, "out", "report.html");
            var saved = Script("--compare", P("a.txt"), P("b.txt"), "--patch", patch, "--report", report);
            Equal(ScriptExit.Found, saved.Code, "saving still says different");
            Check(File.ReadAllText(patch).Contains("+TWO") && !saved.Output.Contains("+TWO"), "the patch saved instead of printed");
            Check(File.ReadAllText(report).Contains("<html") && saved.Output.Contains("Report saved: " + report), "the report saved");
            Equal("one\ntwo\nthree\n", File.ReadAllText(P("a.txt")), "the files are only read");
        }

        /// <summary>Two folders: each file that isn't the same, the usual names left out, and the report.</summary>
        private static void TestCompareFoldersCommand()
        {
            var left = MakeFolder("cl", ("same.txt", "x"), ("changed.txt", "one"), ("gone.txt", "g"), ("bin/out.dll", "1"));
            var right = MakeFolder("cr", ("same.txt", "x"), ("changed.txt", "two"), ("new.txt", "n"), ("bin/out.dll", "2"));
            var r = Script("--compare", left, right);
            Equal(ScriptExit.Found, r.Code, "different: 1");
            Check(r.Output.Contains("different   changed.txt") && r.Output.Contains("only-left   gone.txt") && r.Output.Contains("only-right  new.txt"), "each difference: " + r.Output);
            Check(!r.Output.Contains("same.txt") && !r.Output.Contains("out.dll"), "the same and the usual left-out names aren't listed");
            Check(r.Output.Contains("4 files: 1 the same, 1 different, 1 only on the left, 1 only on the right, 0 couldn't be read."), "the summary: " + r.Output);
            Check(Script("--compare", left, right, "--include-usual").Output.Contains("out.dll"), "--include-usual compares bin too");

            var copy = MakeFolder("cc", ("same.txt", "x"), ("changed.txt", "one"), ("gone.txt", "g"));
            var same = Script("--compare", left, copy, "--report", Path.Combine(_root, "folders.html"));
            Equal(ScriptExit.Done, same.Code, "the same folders: 0");
            Check(same.Output.Contains("The folders are the same (3 files).") && File.Exists(Path.Combine(_root, "folders.html")), "said, and the report saved");
        }

        /// <summary>Mistakes: 2 with what's wrong; missing files: 3.</summary>
        private static void TestCommandMistakes()
        {
            var dir = MakeFolder("cm", ("a.txt", "a"), ("sub/", null));
            string P(string n) => Path.Combine(dir, n);
            Equal(ScriptExit.WrongUse, Script("--compare", P("a.txt")).Code, "one file");
            Equal(ScriptExit.WrongUse, Script("--compare", P("a.txt"), P("sub")).Code, "a file and a folder");
            Equal(ScriptExit.WrongUse, Script("--compare", P("a.txt"), P("a.txt"), "--whitespace", "odd").Code, "an unknown choice");
            Equal(ScriptExit.WrongUse, Script("--compare", P("a.txt"), P("a.txt"), "--reprot", "x").Code, "an unknown option");
            Equal(ScriptExit.WrongUse, Script("--compare", P("a.txt"), P("a.txt"), "--ignore", "(").Code, "a broken pattern");
            var over = Script("--compare", P("a.txt"), P("a.txt"), "--report", P("a.txt"));
            Equal(ScriptExit.WrongUse, over.Code, "never saved over a file compared");
            Check(over.Output.Contains("--help"), "points to --help");
            Equal("a", File.ReadAllText(P("a.txt")), "the file is untouched");
            Equal(ScriptExit.Failed, Script("--compare", P("a.txt"), P("missing.txt")).Code, "a missing file: 3");
            Equal(ScriptExit.WrongUse, Script("--frobnicate").Code, "an unknown command");
        }

        /// <summary>Help, version, and which command lines are for scripts.</summary>
        private static void TestHelpAndVersion()
        {
            var help = Script("--help");
            Equal(ScriptExit.Done, help.Code, "help: 0");
            Check(help.Output.Contains("--compare <left> <right>") && help.Output.Contains("Exit codes:"), "lists the commands and exit codes");
            Check(Script("--version").Output.StartsWith(AppInfo.Name + " "), "the version");
            Check(Commands.IsScript(new[] { "--compare", "a", "b" }) && Commands.IsScript(new[] { "/?" }), "script command lines");
            Check(!Commands.IsScript(new[] { "a.txt", "b.txt" }) && !Commands.IsScript(new[] { "--merge", "a", "b", "c" }) && !Commands.IsScript(new[] { "--pick", "a" }), "window command lines");
        }
    }
}
