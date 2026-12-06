// Tests of the three-way merge: worked examples, and many made-up files changed in different places on each side, where
// the merge must give exactly what applying both sets of changes gives.
using System;
using System.Collections.Generic;
using System.Linq;
using Kududiff.Core;

namespace Kududiff.Tests
{
    public static partial class Program
    {
        private static void TestMergeTakesEachSidesOwnChanges()
        {
            var original = Lines("one", "two", "three", "four", "five", "six");
            var yours = Lines("one", "TWO", "three", "four", "five", "six");
            var theirs = Lines("one", "two", "three", "four", "five", "six", "seven");
            var m = Merge3.Run(original, yours, theirs);
            Equal(0, m.Conflicts.Count(), "no conflicts");
            Equal(2, m.TakenByThemselves, "two changes taken by themselves");
            Equal(Lines("one", "TWO", "three", "four", "five", "six", "seven"), m.Text(), "both changes in the result");
            Equal(MergeKind.Yours, m.Regions.First(r => r.Kind != MergeKind.Same).Kind, "the first from yours");
            Equal(MergeKind.Theirs, m.Regions.Last().Kind, "the last from theirs");
        }

        private static void TestMergeTakesTheSameChangeOnce()
        {
            var original = Lines("a", "b", "c");
            var both = Lines("a", "B", "c", "d");
            var m = Merge3.Run(original, both, both);
            Equal(0, m.Conflicts.Count(), "no conflicts");
            Equal(both, m.Text(), "taken once");
            Check(m.Regions.Any(r => r.Kind == MergeKind.Both), "marked as the same change on both sides");
        }

        private static void TestMergeConflictIsDecidedByThePerson()
        {
            var original = Lines("start", "colour = red", "middle", "size = 1", "end");
            var yours = Lines("start", "colour = blue", "middle", "size = 1", "end");
            var theirs = Lines("start", "colour = green", "middle", "size = 2", "end");
            var m = Merge3.Run(original, yours, theirs);
            var conflict = m.Conflicts.Single();
            Check(conflict.Yours.SequenceEqual(new[] { "colour = blue" }) && conflict.Theirs.SequenceEqual(new[] { "colour = green" }), "the conflict is the one line");
            Check(conflict.Original.SequenceEqual(new[] { "colour = red" }), "with the original line");
            Equal(1, m.Undecided, "one to decide");
            Equal(Lines("start", "<<<<<<< mine.txt", "colour = blue", "=======", "colour = green", ">>>>>>> theirs.txt", "middle", "size = 2", "end"),
                m.Text("mine.txt", "theirs.txt"), "undecided: written with conflict marks, theirs' other change taken");
            Check(Merge3.HasConflictMarks(m.Text()), "the marks are found again");

            conflict.Choice = MergeChoice.Yours;
            Equal(Lines("start", "colour = blue", "middle", "size = 2", "end"), m.Text(), "yours");
            conflict.Choice = MergeChoice.TheirsThenYours;
            Equal(Lines("start", "colour = green", "colour = blue", "middle", "size = 2", "end"), m.Text(), "theirs then yours");
            conflict.Choice = MergeChoice.Original;
            Equal(Lines("start", "colour = red", "middle", "size = 2", "end"), m.Text(), "the original");
            conflict.Choice = MergeChoice.Own;
            conflict.Own = new List<string> { "colour = teal" };
            Equal(Lines("start", "colour = teal", "middle", "size = 2", "end"), m.Text(), "written by hand");
            Equal(0, m.Undecided, "nothing left to decide");
            Check(!Merge3.HasConflictMarks(m.Text()), "no marks left");
        }

        private static void TestMergeConflictIsTrimmedToWhatDiffers()
        {
            var original = Lines("x", "old", "y");
            var yours = Lines("x", "same first", "mine", "same last", "y");
            var theirs = Lines("x", "same first", "theirs", "same last", "y");
            var m = Merge3.Run(original, yours, theirs);
            var conflict = m.Conflicts.Single();
            Check(conflict.Yours.SequenceEqual(new[] { "mine" }) && conflict.Theirs.SequenceEqual(new[] { "theirs" }), "only the lines that differ");
            conflict.Choice = MergeChoice.Theirs;
            Equal(Lines("x", "same first", "theirs", "same last", "y"), m.Text(), "the lines both added are kept once");
        }

        private static void TestMergeLineBreaksAndEmptyFiles()
        {
            var m = Merge3.Run("a\r\nb\r\nc\r\nd\r\n", "a\r\nB\r\nc\r\nd\r\n", "a\nb\nc\nd\ne");
            Equal("a\r\nB\r\nc\r\nd\r\ne", m.Text(), "yours' line breaks; theirs added a last line without one");
            var next = Merge3.Run(Lines("a", "b", "c"), Lines("a", "B", "c"), Lines("a", "b", "added", "c"));
            Equal(1, next.Conflicts.Count(), "a change right next to the other side's is a conflict, as in Git");
            Equal("new\n", Merge3.Run("", "", "new\n").Text(), "added to an empty file");
            Equal(string.Empty, Merge3.Run("gone\n", "", "gone\n").Text(), "emptied on one side");
            var both = Merge3.Run("", "mine\n", "theirs\n");
            Equal(1, both.Conflicts.Count(), "both added to an empty file: a conflict");
        }

        /// <summary>
        /// Made-up files: yours changes only the first half, theirs only the second (with untouched lines between), so the
        /// merge must have no conflicts and give the original with both sets of changes.
        /// </summary>
        private static void TestMergeMatchesBothChangesAppliedByHand()
        {
            var rnd = new Random(20261206);
            for (var round = 0; round < 400; round++)
            {
                var count = rnd.Next(4, 40);
                var original = Enumerable.Range(0, count).Select(n => "line " + n).ToList();
                var middle = count / 2;
                var yoursEdits = Edits(rnd, 0, middle - 1, "y" + round);
                var theirsEdits = Edits(rnd, middle + 1, count, "t" + round);
                var yours = Apply(original, yoursEdits);
                var theirs = Apply(original, theirsEdits);
                var expected = Apply(original, yoursEdits.Concat(theirsEdits).ToList());
                foreach (var algorithm in new[] { DiffAlgorithm.Standard, DiffAlgorithm.Patience })
                {
                    var m = Merge3.Run(Join(original), Join(yours), Join(theirs), algorithm);
                    Equal(0, m.Conflicts.Count(), $"round {round} ({algorithm}): no conflicts");
                    Equal(Join(expected), m.Text(), $"round {round} ({algorithm}): both changes");
                    // And the other way round: theirs as yours gives the same.
                    Equal(Join(expected), Merge3.Run(Join(original), Join(theirs), Join(yours), algorithm).Text(), $"round {round} ({algorithm}): sides swapped");
                }
                // Changing nothing on one side gives the other side exactly.
                Equal(Join(yours), Merge3.Run(Join(original), Join(yours), Join(original)).Text(), $"round {round}: theirs unchanged");
            }
        }

        /// <summary>Random changes to lines from..to (exclusive): each line kept, changed, removed, or with lines added after it.</summary>
        private static Dictionary<int, List<string>> Edits(Random rnd, int from, int to, string tag)
        {
            var edits = new Dictionary<int, List<string>>();
            for (var n = from; n < to; n++)
            {
                switch (rnd.Next(5))
                {
                    case 0: edits[n] = new List<string> { tag + " changed " + n }; break;
                    case 1: edits[n] = new List<string>(); break;
                    case 2: edits[n] = new List<string> { "line " + n, tag + " added after " + n, tag + " and another " + n }; break;
                }
            }
            return edits;
        }

        /// <summary>The original with the edits made (each line replaced by its edit's lines).</summary>
        private static List<string> Apply(List<string> original, IEnumerable<KeyValuePair<int, List<string>>> edits)
        {
            var map = edits.ToDictionary(e => e.Key, e => e.Value);
            var result = new List<string>();
            for (var n = 0; n < original.Count; n++) result.AddRange(map.TryGetValue(n, out var lines) ? lines : new List<string> { original[n] });
            return result;
        }

        private static string Join(List<string> lines) => lines.Count == 0 ? string.Empty : string.Join("\n", lines) + "\n";
    }
}
