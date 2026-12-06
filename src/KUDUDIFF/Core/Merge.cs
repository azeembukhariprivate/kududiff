// Three-way merge: two changed copies of the same file (yours and theirs) put together, using the original they both
// came from. A part changed on one side only is taken from that side by itself; a part changed the same way on both
// sides is taken once; a part changed differently on both sides is a conflict for the person to decide.
// lang.py: only Lang.T texts
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Kududiff.Core
{
    /// <summary>What happened to a part of the file.</summary>
    public enum MergeKind
    {
        /// <summary>The same in all three.</summary>
        Same,
        /// <summary>Changed in yours only: yours is taken.</summary>
        Yours,
        /// <summary>Changed in theirs only: theirs is taken.</summary>
        Theirs,
        /// <summary>Changed the same way in both: taken once.</summary>
        Both,
        /// <summary>Changed differently in both: the person decides.</summary>
        Conflict
    }

    /// <summary>What to use for a conflict.</summary>
    public enum MergeChoice
    {
        /// <summary>Not decided yet (saved with conflict marks).</summary>
        Undecided,
        Yours,
        Theirs,
        /// <summary>Yours, then theirs.</summary>
        YoursThenTheirs,
        /// <summary>Theirs, then yours.</summary>
        TheirsThenYours,
        /// <summary>The original, as it was before either change.</summary>
        Original,
        /// <summary>Text the person wrote (<see cref="MergeRegion.Own"/>).</summary>
        Own
    }

    /// <summary>A part of the file: its lines in the original, yours and theirs, and for a conflict what to use.</summary>
    public sealed class MergeRegion
    {
        public MergeKind Kind { get; set; }
        /// <summary>Its lines in the original.</summary>
        public List<string> Original { get; set; } = new List<string>();
        /// <summary>Its lines in yours.</summary>
        public List<string> Yours { get; set; } = new List<string>();
        /// <summary>Its lines in theirs.</summary>
        public List<string> Theirs { get; set; } = new List<string>();
        /// <summary>For a conflict: what to use.</summary>
        public MergeChoice Choice { get; set; }
        /// <summary>For a conflict decided by hand: the lines written.</summary>
        public List<string> Own { get; set; } = new List<string>();

        /// <summary>True for a conflict not decided yet.</summary>
        public bool Undecided => Kind == MergeKind.Conflict && Choice == MergeChoice.Undecided;

        /// <summary>The lines this part puts into the result (null for an undecided conflict).</summary>
        public List<string> Result
        {
            get
            {
                switch (Kind)
                {
                    case MergeKind.Same:
                    case MergeKind.Yours:
                    case MergeKind.Both:
                        return Yours;
                    case MergeKind.Theirs:
                        return Theirs;
                }
                switch (Choice)
                {
                    case MergeChoice.Yours: return Yours;
                    case MergeChoice.Theirs: return Theirs;
                    case MergeChoice.YoursThenTheirs: return Yours.Concat(Theirs).ToList();
                    case MergeChoice.TheirsThenYours: return Theirs.Concat(Yours).ToList();
                    case MergeChoice.Original: return Original;
                    case MergeChoice.Own: return Own;
                    default: return null;
                }
            }
        }
    }

    /// <summary>A merge: its parts, and how the result is written.</summary>
    public sealed class MergeResult
    {
        /// <summary>The parts, in order.</summary>
        public List<MergeRegion> Regions { get; } = new List<MergeRegion>();
        /// <summary>The line break the result uses (yours).</summary>
        public string NewLine { get; set; } = "\r\n";
        /// <summary>Whether the result ends with a line break.</summary>
        public bool EndsWithNewLine { get; set; }

        /// <summary>The conflicts.</summary>
        public IEnumerable<MergeRegion> Conflicts => Regions.Where(r => r.Kind == MergeKind.Conflict);
        /// <summary>How many conflicts aren't decided yet.</summary>
        public int Undecided => Regions.Count(r => r.Undecided);
        /// <summary>How many parts were taken by themselves (changed on one side, or the same way on both).</summary>
        public int TakenByThemselves => Regions.Count(r => r.Kind == MergeKind.Yours || r.Kind == MergeKind.Theirs || r.Kind == MergeKind.Both);

        /// <summary>
        /// The merged text. Undecided conflicts are written with the usual conflict marks (as Git writes them), so
        /// nothing is lost and they can be found and finished later.
        /// </summary>
        public string Text(string yoursName = "yours", string theirsName = "theirs")
        {
            var lines = new List<string>();
            foreach (var r in Regions)
            {
                var result = r.Result;
                if (result != null)
                {
                    lines.AddRange(result);
                    continue;
                }
                lines.Add("<<<<<<< " + yoursName);
                lines.AddRange(r.Yours);
                lines.Add("=======");
                lines.AddRange(r.Theirs);
                lines.Add(">>>>>>> " + theirsName);
            }
            if (lines.Count == 0) return string.Empty;
            var text = new StringBuilder();
            for (var i = 0; i < lines.Count; i++)
            {
                text.Append(lines[i]);
                if (i < lines.Count - 1 || EndsWithNewLine) text.Append(NewLine);
            }
            return text.ToString();
        }
    }

    public static class Merge3
    {
        /// <summary>Added to yours' name for the merged file suggested ("notes (merged).txt"); file names stay in English.</summary>
        public const string MergedSuffix = " (merged)";

        /// <summary>
        /// Merges yours and theirs, both changed from the original. Lines are compared exactly (line breaks aside); the
        /// result uses yours' line breaks.
        /// </summary>
        public static MergeResult Run(string original, string yours, string theirs, DiffAlgorithm algorithm = DiffAlgorithm.Standard)
        {
            var o = TextFile.SplitLines(original);
            var a = TextFile.SplitLines(yours);
            var b = TextFile.SplitLines(theirs);
            var result = new MergeResult
            {
                NewLine = TextFile.NewLineOf(string.IsNullOrEmpty(yours) ? theirs : yours),
                EndsWithNewLine = EndsWithNewLine(original, yours, theirs)
            };

            // Each different line gets a number, so equal lines have equal numbers.
            var ids = new Dictionary<string, int>(StringComparer.Ordinal);
            int[] Ids(List<string> lines) => lines.Select(l => ids.TryGetValue(l, out var n) ? n : ids[l] = ids.Count).ToArray();
            var oi = Ids(o);
            var ai = Ids(a);
            var bi = Ids(b);
            var toA = Map(Lcs.Match(oi, ai, algorithm), o.Count);
            var toB = Map(Lcs.Match(oi, bi, algorithm), o.Count);

            int i = 0, j = 0, k = 0;
            while (i < o.Count || j < a.Count || k < b.Count)
            {
                // A line the same in all three, right where each copy is: part of what's unchanged.
                if (i < o.Count && toA[i] == j && toB[i] == k)
                {
                    Add(result, MergeKind.Same, o, i, i + 1, a, j, j + 1, b, k, k + 1);
                    i++;
                    j++;
                    k++;
                    continue;
                }
                // Otherwise a changed part, up to the next original line found in both copies.
                var p = i;
                while (p < o.Count && (toA[p] < 0 || toB[p] < 0)) p++;
                var jEnd = p < o.Count ? toA[p] : a.Count;
                var kEnd = p < o.Count ? toB[p] : b.Count;
                Changed(result, o, i, p, a, j, jEnd, b, k, kEnd);
                i = p;
                j = jEnd;
                k = kEnd;
            }
            return result;
        }

        /// <summary>Where each original line is in the copy (-1 where it's gone).</summary>
        private static int[] Map(List<(int A, int B)> matches, int count)
        {
            var map = Enumerable.Repeat(-1, count).ToArray();
            foreach (var (x, y) in matches) map[x] = y;
            return map;
        }

        /// <summary>Sorts out a changed part: one side's change, the same change, or a conflict (trimmed to what differs).</summary>
        private static void Changed(MergeResult result, List<string> o, int o1, int o2, List<string> a, int a1, int a2, List<string> b, int b1, int b2)
        {
            var yoursSame = Same(o, o1, o2, a, a1, a2);
            var theirsSame = Same(o, o1, o2, b, b1, b2);
            if (yoursSame && theirsSame)
            {
                if (o2 > o1) Add(result, MergeKind.Same, o, o1, o2, a, a1, a2, b, b1, b2);
                return;
            }
            if (yoursSame)
            {
                Add(result, MergeKind.Theirs, o, o1, o2, a, a1, a2, b, b1, b2);
                return;
            }
            if (theirsSame || Same(a, a1, a2, b, b1, b2))
            {
                Add(result, theirsSame ? MergeKind.Yours : MergeKind.Both, o, o1, o2, a, a1, a2, b, b1, b2);
                return;
            }
            // Both changed differently: lines both put at the start or end are taken as they are, and only the middle,
            // where they differ, is the conflict.
            var head = 0;
            while (a1 + head < a2 && b1 + head < b2 && a[a1 + head] == b[b1 + head]) head++;
            var tail = 0;
            while (a2 - tail - 1 >= a1 + head && b2 - tail - 1 >= b1 + head && a[a2 - tail - 1] == b[b2 - tail - 1]) tail++;
            if (head > 0) Add(result, MergeKind.Both, o, o1, o1, a, a1, a1 + head, b, b1, b1 + head);
            Add(result, MergeKind.Conflict, o, o1, o2, a, a1 + head, a2 - tail, b, b1 + head, b2 - tail);
            if (tail > 0) Add(result, MergeKind.Both, o, o2, o2, a, a2 - tail, a2, b, b2 - tail, b2);
        }

        /// <summary>Adds lines to the result, joined to the part before when it's of the same kind (never for conflicts).</summary>
        private static void Add(MergeResult result, MergeKind kind, List<string> o, int o1, int o2, List<string> a, int a1, int a2, List<string> b, int b1, int b2)
        {
            var last = result.Regions.Count > 0 ? result.Regions[result.Regions.Count - 1] : null;
            var region = last != null && last.Kind == kind && kind != MergeKind.Conflict ? last : null;
            if (region == null)
            {
                region = new MergeRegion { Kind = kind };
                result.Regions.Add(region);
            }
            region.Original.AddRange(o.GetRange(o1, o2 - o1));
            region.Yours.AddRange(a.GetRange(a1, a2 - a1));
            region.Theirs.AddRange(b.GetRange(b1, b2 - b1));
        }

        /// <summary>True when two runs of lines are the same.</summary>
        private static bool Same(List<string> x, int x1, int x2, List<string> y, int y1, int y2)
        {
            if (x2 - x1 != y2 - y1) return false;
            for (var n = 0; n < x2 - x1; n++)
                if (!string.Equals(x[x1 + n], y[y1 + n], StringComparison.Ordinal)) return false;
            return true;
        }

        /// <summary>Whether the result ends with a line break: as yours, unless only theirs changed that.</summary>
        private static bool EndsWithNewLine(string original, string yours, string theirs)
        {
            bool Ends(string t) => !string.IsNullOrEmpty(t) && (t.EndsWith("\n") || t.EndsWith("\r"));
            if (string.IsNullOrEmpty(yours)) return Ends(theirs);
            return Ends(yours) == Ends(original) ? Ends(theirs) : Ends(yours);
        }

        /// <summary>
        /// True when a text still has conflict marks in it (a merge saved before every conflict was decided).
        /// </summary>
        public static bool HasConflictMarks(string text)
        {
            var lines = TextFile.SplitLines(text ?? string.Empty);
            return lines.Any(l => l.StartsWith("<<<<<<< ", StringComparison.Ordinal)) && lines.Any(l => l == "=======") &&
                   lines.Any(l => l.StartsWith(">>>>>>> ", StringComparison.Ordinal));
        }
    }
}
