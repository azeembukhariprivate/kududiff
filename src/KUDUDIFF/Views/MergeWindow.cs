using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Kududiff.Controls;
using Kududiff.Core;

namespace Kududiff.Views
{
    /// <summary>
    /// Three-way merge: the original file and two changed copies (yours and theirs) put together. Changes made in one copy
    /// only are taken by themselves; where both copies changed the same lines differently, the person chooses (yours,
    /// theirs, both, the original, or their own text). The result is saved as a new file, or over yours (keeping a .bak).
    /// </summary>
    public sealed class MergeWindow : Window
    {
        /// <summary>The three files: the original, yours and theirs (null until chosen).</summary>
        private readonly string[] _paths = new string[3];
        /// <summary>The paths shown above the parts.</summary>
        private readonly TextBlock[] _pathTexts = { Ui.Text(string.Empty, 13, bold: true), Ui.Text(string.Empty, 13, bold: true), Ui.Text(string.Empty, 13, bold: true) };
        /// <summary>The parts of the merge, one card each.</summary>
        private readonly StackPanel _parts = new StackPanel();
        /// <summary>Scrolls the parts.</summary>
        private readonly ScrollViewer _scroll;
        /// <summary>What's shown before the three files are chosen.</summary>
        private readonly Border _placeholder;
        /// <summary>The counts under the parts.</summary>
        private readonly TextBlock _summary = Ui.Text(string.Empty, 12.5);
        /// <summary>A message that goes away by itself.</summary>
        private readonly TextBlock _message = Ui.Subtle(string.Empty, 12.5, false);
        /// <summary>Buttons that work only once there's a result.</summary>
        private readonly List<Button> _needResult = new List<Button>();
        /// <summary>Saves to the file asked for on the command line (shown only then).</summary>
        private readonly Button _saveToOutput;
        /// <summary>Each conflict's card, in order, to go from one to the next.</summary>
        private readonly List<FrameworkElement> _conflictCards = new List<FrameworkElement>();
        /// <summary>The conflict gone to last (-1 for none).</summary>
        private int _at = -1;

        /// <summary>Makes the window: the three files, the buttons, the parts and the counts.</summary>
        public MergeWindow()
        {
            Width = 1180;
            Height = 840;
            MinWidth = 860;
            MinHeight = 520;
            Dialogs.Prepare(this, Lang.T("Merge three files") + " - " + AppInfo.Name);

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Header: the name, comparing files, settings and about.
            var header = Ui.Columns(Ui.Auto, Ui.Star(), Ui.Auto, Ui.Auto, Ui.Auto);
            header.Margin = new Thickness(16, 10, 12, 10);
            header.Children.Add(Ui.Row(LogoTile.Create(26), Ui.Text(AppInfo.Name, 15, bold: true).Margin(10, 0, 0, 0), Ui.Subtle("Merge three files", 13, false).Margin(12, 2, 0, 0)).At(0, 0));
            var files = Ui.Button("Compare files", "IconFile", "GhostButton", (s, e) => App.ShowFileWindow());
            files.ToolTip = "Compare two files side by side";
            header.Children.Add(files.At(0, 2));
            header.Children.Add(Ui.Button("Settings", "IconSettings", "GhostButton", (s, e) => new SettingsWindow(this).ShowDialog()).At(0, 3));
            header.Children.Add(Ui.Button("About", "IconInfo", "GhostButton", (s, e) => About.Show(this)).At(0, 4));
            root.Children.Add(new Border { Child = header, BorderThickness = new Thickness(0, 0, 0, 1) }
                .Res(Border.BackgroundProperty, "SurfaceBg").Res(Border.BorderBrushProperty, "BorderBrush").At(0));

            // Toolbar.
            var tools = new WrapPanel { Margin = new Thickness(12, 6, 12, 6) };
            Button Tool(string text, string icon, string tip, Action action, bool needResult = true)
            {
                var b = Ui.Small(Ui.Button(text, icon, "GhostButton", (s, e) => action()));
                b.ToolTip = tip;
                b.Margin = new Thickness(0, 0, 2, 0);
                if (needResult) _needResult.Add(b);
                tools.Children.Add(b);
                return b;
            }
            void Gap() => tools.Children.Add(Ui.Divider(true));
            Tool("Previous conflict", "IconUp", "Go to the previous conflict (Alt+Up)", () => Step(-1));
            Tool("Next conflict", "IconDown", "Go to the next conflict (Alt+Down)", () => Step(1));
            Gap();
            Tool("Yours for the rest", "IconArrowLeft", "Use yours for every conflict not decided yet", () => DecideRest(MergeChoice.Yours));
            Tool("Theirs for the rest", "IconArrowRight", "Use theirs for every conflict not decided yet", () => DecideRest(MergeChoice.Theirs));
            Gap();
            _saveToOutput = Tool("Save", "IconSave", "Save the result to the file it was asked for (Ctrl+S)", () => SaveTo(OutputPath));
            _saveToOutput.Visibility = Visibility.Collapsed;
            Tool("Save as…", "IconSave", "Save the result as a new file (Ctrl+Shift+S)", SaveAs);
            Tool("Save over yours", "IconExport", "Put the result in your file; the old one is kept as a .bak file when that's on in Settings", SaveOverYours);
            Gap();
            Tool("Merge again", "IconRefresh", "Read the three files again and start over (F5)", Merge, false);
            root.Children.Add(new Border { Child = tools, BorderThickness = new Thickness(0, 0, 0, 1) }
                .Res(Border.BackgroundProperty, "SurfaceBg").Res(Border.BorderBrushProperty, "BorderBrush").At(1));

            // The three files, each with a button to choose it.
            var chosen = Ui.Columns(Ui.Star(), Ui.Px(12), Ui.Star(), Ui.Px(12), Ui.Star());
            chosen.Margin = new Thickness(14, 8, 14, 8);
            string[] labels = { "Original", "Yours", "Theirs" };
            string[] tips = { "The file as it was before either change", "Your changed copy", "The other changed copy" };
            for (var i = 0; i < 3; i++) chosen.Children.Add(FileHeader(i, labels[i], tips[i]).At(0, i * 2));
            root.Children.Add(chosen.At(2));

            // The parts, and a drop area until the three files are chosen.
            var body = new Grid { AllowDrop = true, Margin = new Thickness(14, 0, 14, 8) };
            _parts.Margin = new Thickness(10, 8, 10, 8);
            _scroll = new ScrollViewer { Content = _parts, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            body.Children.Add(new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = _scroll }
                .Res(Border.BorderBrushProperty, "BorderBrush").Res(Border.BackgroundProperty, "SurfaceBg"));
            var drop = Ui.Column(
                Ui.Icon("IconTwoWay", 34).Res(System.Windows.Documents.TextElement.ForegroundProperty, "SubtleText"),
                Ui.Text("Choose three files", 16, bold: true).Margin(0, 12, 0, 4),
                Ui.Subtle("The original, and two copies of it that were changed separately (yours and theirs)", 12.5).Margin(0, 0, 0, 10),
                Ui.Row(Ui.Button("Original…", "IconFile", "PrimaryButton", (s, e) => Pick(0)),
                       Ui.Button("Yours…", "IconFile", "SecondaryButton", (s, e) => Pick(1)).Margin(8, 0, 0, 0),
                       Ui.Button("Theirs…", "IconFile", "SecondaryButton", (s, e) => Pick(2)).Margin(8, 0, 0, 0)),
                Ui.Subtle("Changes made in only one copy are taken by themselves. Where both copies changed the same lines differently, you choose. Or drop the three files here, the original first.", 12).Margin(0, 16, 0, 0));
            foreach (FrameworkElement child in drop.Children) child.HorizontalAlignment = HorizontalAlignment.Center;
            foreach (var t in drop.Children.OfType<TextBlock>())
            {
                t.TextAlignment = TextAlignment.Center;
                t.MaxWidth = 520;
            }
            drop.HorizontalAlignment = HorizontalAlignment.Center;
            drop.VerticalAlignment = VerticalAlignment.Center;
            _placeholder = new Border { BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(10), Child = drop }
                .Res(Border.BackgroundProperty, "SurfaceBg").Res(Border.BorderBrushProperty, "InputBorder");
            body.Children.Add(_placeholder);
            body.PreviewDragOver += (s, e) =>
            {
                e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            body.PreviewDrop += (s, e) =>
            {
                if (!(e.Data.GetData(DataFormats.FileDrop) is string[] dropped) || dropped.Length == 0) return;
                e.Handled = true;
                Dropped(dropped);
            };
            root.Children.Add(body.At(3));

            // Status: the summary, a message, and what the colours mean.
            var status = Ui.Columns(Ui.Auto, Ui.Star(), Ui.Auto);
            _summary.TextTrimming = TextTrimming.CharacterEllipsis;
            status.Children.Add(_summary.At(0, 0));
            _message.TextTrimming = TextTrimming.CharacterEllipsis;
            status.Children.Add(_message.Margin(18, 0, 12, 0).At(0, 1));
            status.Children.Add(Ui.Row(Swatch("DiffInsertLine", "Taken by itself"), Swatch("DiffDeleteLine", "Conflict"), Swatch("DiffChangeLine", "Decided")).At(0, 2));
            root.Children.Add(new Border { Child = status, Padding = new Thickness(16, 8, 16, 8), BorderThickness = new Thickness(0, 1, 0, 0) }
                .Res(Border.BackgroundProperty, "SurfaceBg").Res(Border.BorderBrushProperty, "BorderBrush").At(4));
            Content = root;

            PreviewKeyDown += OnKey;
            UpdateState();
        }

        /// <summary>The merge shown (null before the three files are chosen).</summary>
        public MergeResult Result { get; private set; }
        /// <summary>Where "Save" writes (from the command line, as a version control tool asks); null otherwise.</summary>
        public string OutputPath { get; private set; }
        /// <summary>True once the result was saved to <see cref="OutputPath"/> with every conflict decided.</summary>
        public bool Finished { get; private set; }
        /// <summary>For the self-test: save without asking.</summary>
        public bool SkipQuestions { get; set; }

        /// <summary>Opens three files and merges them; with an output file, "Save" writes there.</summary>
        public void Open(string original, string yours, string theirs, string output = null)
        {
            _paths[0] = original;
            _paths[1] = yours;
            _paths[2] = theirs;
            OutputPath = string.IsNullOrEmpty(output) ? null : Path.GetFullPath(output);
            _saveToOutput.Visibility = OutputPath == null ? Visibility.Collapsed : Visibility.Visible;
            if (OutputPath != null && _saveToOutput.Content is StackPanel label) label.Children.OfType<TextBlock>().Last().Text = Lang.T("Save to {0}", Path.GetFileName(OutputPath));
            Merge();
        }

        /// <summary>A file's heading: what it is, its path, and a button to choose it.</summary>
        private UIElement FileHeader(int index, string label, string tip)
        {
            var grid = Ui.Columns(Ui.Auto, Ui.Star(), Ui.Auto);
            grid.Children.Add(Ui.Subtle(label, 12.5, false).Tip(tip).Margin(0, 0, 8, 0).At(0, 0));
            var path = _pathTexts[index];
            path.TextTrimming = TextTrimming.CharacterEllipsis;
            path.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(path.At(0, 1));
            var choose = Ui.Small(Ui.Button("Choose…", "IconFile", "GhostButton", (s, e) => Pick(index)));
            choose.ToolTip = tip;
            grid.Children.Add(choose.Margin(6, 0, 0, 0).At(0, 2));
            return grid;
        }

        /// <summary>Asks for one of the three files.</summary>
        private void Pick(int index)
        {
            string[] titles = { "Choose the original file", "Choose your changed copy", "Choose their changed copy" };
            var path = Dialogs.PickFile(this, titles[index], "All files|*.*");
            if (path == null) return;
            _paths[index] = path;
            Merge();
        }

        /// <summary>Files dropped: three fill the three places in order; fewer fill the empty places.</summary>
        private void Dropped(string[] dropped)
        {
            var files = dropped.Where(File.Exists).ToList();
            if (files.Count >= 3)
            {
                for (var i = 0; i < 3; i++) _paths[i] = files[i];
                if (files.Count > 3) ShowMessage(Lang.T("Only the first three files are used."));
            }
            else
            {
                foreach (var f in files)
                {
                    var empty = Array.IndexOf(_paths, null);
                    if (empty < 0) break;
                    _paths[empty] = f;
                }
            }
            Merge();
        }

        /// <summary>Reads the three files and merges them (when all three are chosen).</summary>
        private void Merge()
        {
            string[] names = { "Original", "Yours", "Theirs" };
            for (var i = 0; i < 3; i++)
            {
                _pathTexts[i].Text = _paths[i] == null ? Lang.T("not chosen yet") : _paths[i];
                _pathTexts[i].ToolTip = _paths[i];
            }
            Result = null;
            if (_paths.Any(p => p == null))
            {
                Fill();
                return;
            }
            var texts = new string[3];
            for (var i = 0; i < 3; i++)
            {
                try
                {
                    var file = TextFile.Read(_paths[i]);
                    if (file.IsDocument)
                    {
                        Dialogs.Error(this, Lang.T("{0} is a Word, Excel, PowerPoint or PDF file. Only text and code files can be merged.", Path.GetFileName(_paths[i])));
                        _paths[i] = null;
                        Merge();
                        return;
                    }
                    texts[i] = file.Text;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException)
                {
                    Dialogs.Error(this, Lang.T("{0} couldn't be read: {1}", Lang.T(names[i]), ex.Message));
                    _paths[i] = null;
                    Merge();
                    return;
                }
            }
            Result = Merge3.Run(texts[0], texts[1], texts[2], Settings.Options.Algorithm);
            Title = Path.GetFileName(_paths[1]) + " + " + Path.GetFileName(_paths[2]) + " - " + AppInfo.Name;
            Fill();
            if (Result.Conflicts.Any()) Step(1);
        }

        /// <summary>Shows the parts of the merge (or the drop area), and the counts.</summary>
        private void Fill()
        {
            _parts.Children.Clear();
            _conflictCards.Clear();
            _at = -1;
            _placeholder.Visibility = Result == null ? Visibility.Visible : Visibility.Collapsed;
            if (Result != null)
            {
                var conflicts = Result.Conflicts.ToList();
                foreach (var region in Result.Regions)
                {
                    switch (region.Kind)
                    {
                        case MergeKind.Same:
                            _parts.Children.Add(SameCard(region));
                            break;
                        case MergeKind.Conflict:
                            var card = ConflictCard(region, conflicts.IndexOf(region) + 1, conflicts.Count);
                            _conflictCards.Add(card);
                            _parts.Children.Add(card);
                            break;
                        default:
                            _parts.Children.Add(TakenCard(region));
                            break;
                    }
                }
                if (Result.Regions.Count == 0) _parts.Children.Add(Ui.Subtle("All three files are empty.", 13));
            }
            UpdateState();
        }

        /// <summary>Lines the same in all three: a few shown, the rest as a count that opens on a click.</summary>
        private UIElement SameCard(MergeRegion region)
        {
            var lines = region.Yours;
            var panel = new StackPanel { Margin = new Thickness(0, 2, 0, 2) };
            if (lines.Count <= 6)
            {
                panel.Children.Add(Code(lines, "SubtleText"));
                return panel;
            }
            panel.Children.Add(Code(lines.Take(2).ToList(), "SubtleText"));
            var more = Ui.Link(Lang.T("… {0} lines the same in all three (show them)", lines.Count - 4), null);
            more.Margin = new Thickness(0, 2, 0, 2);
            more.Click += (s, e) =>
            {
                var index = panel.Children.IndexOf(more);
                panel.Children.RemoveAt(index);
                panel.Children.Insert(index, Code(lines.Skip(2).Take(lines.Count - 4).ToList(), "SubtleText"));
            };
            panel.Children.Add(more);
            panel.Children.Add(Code(lines.Skip(lines.Count - 2).ToList(), "SubtleText"));
            return panel;
        }

        /// <summary>A change taken by itself: where from, and its lines (or what was removed).</summary>
        private UIElement TakenCard(MergeRegion region)
        {
            string from;
            switch (region.Kind)
            {
                case MergeKind.Yours: from = "Changed in yours only: taken"; break;
                case MergeKind.Theirs: from = "Changed in theirs only: taken"; break;
                default: from = "Changed the same way in both: taken once"; break;
            }
            var result = region.Result;
            var body = new StackPanel();
            body.Children.Add(Ui.Subtle(from, 11.5, false).Margin(0, 0, 0, 3));
            if (result.Count > 0) body.Children.Add(Code(result, "Text"));
            if (region.Original.Count > 0 && result.Count == 0)
                body.Children.Add(Ui.Subtle(Lang.T("{0} line(s) removed:", region.Original.Count), 11.5, false));
            if (region.Original.Count > 0 && result.Count == 0)
                body.Children.Add(Code(region.Original, "SubtleText", strike: true));
            return Bar(body, "DiffInsertLine", "DiffInsertBg");
        }

        /// <summary>A conflict: yours and theirs side by side, the original, the choices, and what's used.</summary>
        private FrameworkElement ConflictCard(MergeRegion region, int number, int count)
        {
            var body = new StackPanel();
            var heading = Ui.Text(Lang.T("Conflict {0} of {1}: both copies changed this differently", number, count), 13, bold: true);
            body.Children.Add(heading);

            var sides = Ui.Columns(Ui.Star(), Ui.Px(12), Ui.Star());
            sides.Margin = new Thickness(0, 8, 0, 0);
            sides.Children.Add(Side("Yours", region.Yours).At(0, 0));
            sides.Children.Add(Side("Theirs", region.Theirs).At(0, 2));
            body.Children.Add(sides);
            if (region.Original.Count > 0)
            {
                var original = Ui.Link(Lang.T("Show the original ({0} line(s))", region.Original.Count), null);
                original.Margin = new Thickness(0, 6, 0, 0);
                original.HorizontalAlignment = HorizontalAlignment.Left;
                original.Click += (s, e) =>
                {
                    var index = body.Children.IndexOf(original);
                    body.Children.RemoveAt(index);
                    body.Children.Insert(index, Ui.Column(Ui.Subtle("Original", 11.5, false).Margin(0, 6, 0, 2), Code(region.Original, "SubtleText")));
                };
                body.Children.Add(original);
            }

            var choices = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            var result = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            var buttons = new List<(Button Button, MergeChoice Choice)>();
            Border card = null;
            void Refresh()
            {
                foreach (var (b, c) in buttons) b.Style = (Style)FindResource(c == region.Choice ? "PrimaryButton" : "SecondaryButton");
                result.Children.Clear();
                if (region.Undecided)
                    result.Children.Add(Ui.Subtle("Not decided yet: saved with conflict marks until you choose.", 11.5, false));
                else
                {
                    var lines = region.Result;
                    result.Children.Add(Ui.Subtle(lines.Count == 0 ? "Uses: nothing (the lines are left out)" : "Uses:", 11.5, false).Margin(0, 0, 0, 2));
                    if (lines.Count > 0) result.Children.Add(Code(lines, "Text"));
                }
                card?.Res(Border.BorderBrushProperty, region.Undecided ? "DiffDeleteLine" : "DiffChangeLine");
                UpdateState();
            }
            void Choice(string text, MergeChoice choice, string tip)
            {
                var b = Ui.Small(Ui.Button(text, null, "SecondaryButton", (s, e) =>
                {
                    region.Choice = choice;
                    Refresh();
                }));
                b.ToolTip = tip;
                b.Margin = new Thickness(0, 0, 6, 6);
                buttons.Add((b, choice));
                choices.Children.Add(b);
            }
            Choice("Use yours", MergeChoice.Yours, "Use your lines here");
            Choice("Use theirs", MergeChoice.Theirs, "Use their lines here");
            Choice("Yours, then theirs", MergeChoice.YoursThenTheirs, "Keep both: your lines first");
            Choice("Theirs, then yours", MergeChoice.TheirsThenYours, "Keep both: their lines first");
            Choice("The original", MergeChoice.Original, "Keep it as it was before either change");
            var write = Ui.Small(Ui.Button("Write it yourself…", "IconEdit", "SecondaryButton", (s, e) =>
            {
                var start = region.Choice == MergeChoice.Own ? region.Own : region.Result ?? region.Yours.Concat(region.Theirs).ToList();
                var own = WriteYourself(start);
                if (own == null) return;
                region.Own = own;
                region.Choice = MergeChoice.Own;
                Refresh();
            }));
            write.ToolTip = "Write the lines to use here";
            write.Margin = new Thickness(0, 0, 6, 6);
            buttons.Add((write, MergeChoice.Own));
            choices.Children.Add(write);
            body.Children.Add(choices);
            body.Children.Add(result);

            card = Bar(body, "DiffDeleteLine", "SurfaceAltBg", 1.5);
            Refresh();
            return card;
        }

        /// <summary>One copy's lines in a conflict, under its name.</summary>
        private static UIElement Side(string name, List<string> lines)
        {
            var panel = new StackPanel();
            panel.Children.Add(Ui.Subtle(name, 11.5, false).Margin(0, 0, 0, 2));
            var code = lines.Count == 0 ? (UIElement)Ui.Subtle("(nothing: the lines were removed)", 11.5, false) : Code(lines, "Text");
            panel.Children.Add(new Border { Child = code, Padding = new Thickness(6, 4, 6, 4), CornerRadius = new CornerRadius(4) }.Res(Border.BackgroundProperty, "SurfaceBg"));
            return panel;
        }

        /// <summary>Asks for the lines to use for a conflict, starting from the ones given. Null when cancelled.</summary>
        private List<string> WriteYourself(List<string> start)
        {
            var box = new TextBox
            {
                Text = string.Join(Environment.NewLine, start),
                AcceptsReturn = true,
                AcceptsTab = true,
                FontSize = 13,
                Height = 260,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(0, 10, 0, 0)
            };
            box.Res(TextBox.FontFamilyProperty, "MonoFont");
            var content = Ui.Column(Ui.Heading("Write it yourself", 17), Ui.Subtle("These lines go into the result in place of the conflict.").Margin(0, 6, 0, 0), box);
            var ok = Ui.Button("Use these lines", null, "PrimaryButton");
            var cancel = Ui.Button("Cancel");
            var window = Dialogs.Dialog(this, Lang.T("Write it yourself"), content, 640, cancel, ok);
            cancel.IsCancel = true;
            List<string> result = null;
            ok.Click += (s, e) =>
            {
                result = box.Text.Length == 0 ? new List<string>() : TextFile.SplitLines(box.Text);
                window.DialogResult = true;
            };
            window.Loaded += (s, e) => box.Focus();
            window.ShowDialog();
            return result;
        }

        /// <summary>Lines in the code font (long lines wrap).</summary>
        private static UIElement Code(List<string> lines, string brush, bool strike = false)
        {
            var text = Ui.Mono(string.Empty, 12.5, brush);
            // Bound rather than set, so the file's own lines are never put into another language (LangUi leaves bound text alone).
            text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding { Source = string.Join("\n", lines.Select(l => l.Replace("\t", "    "))), Mode = System.Windows.Data.BindingMode.OneTime });
            text.TextWrapping = TextWrapping.Wrap;
            if (strike) text.TextDecorations = TextDecorations.Strikethrough;
            return text;
        }

        /// <summary>A card with a coloured bar on its left.</summary>
        private static Border Bar(UIElement body, string barBrush, string background, double thickness = 0)
        {
            var border = new Border
            {
                Child = body,
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 4, 0, 4),
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(4, thickness, thickness, thickness)
            };
            return border.Res(Border.BorderBrushProperty, barBrush).Res(Border.BackgroundProperty, background);
        }

        /// <summary>A small coloured square with its meaning, for the key under the parts.</summary>
        private static UIElement Swatch(string brush, string text)
        {
            var box = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(2), Margin = new Thickness(14, 0, 5, 0) }.Res(Border.BackgroundProperty, brush);
            return Ui.Row(box, Ui.Subtle(text, 12, false));
        }

        // ================================================================== going through and deciding

        /// <summary>Goes to the next (1) or previous (-1) conflict, the ones not decided yet first.</summary>
        public void Step(int direction)
        {
            if (_conflictCards.Count == 0) return;
            var conflicts = Result.Conflicts.ToList();
            var order = Enumerable.Range(1, _conflictCards.Count).Select(n => ((_at + direction * n) % _conflictCards.Count + _conflictCards.Count) % _conflictCards.Count).ToList();
            var next = order.Where(i => conflicts[i].Undecided).Select(i => (int?)i).FirstOrDefault() ?? order.First();
            _at = next;
            var card = _conflictCards[next];
            card.UpdateLayout();
            try
            {
                var top = card.TransformToAncestor(_parts).Transform(new Point(0, 0)).Y;
                _scroll.ScrollToVerticalOffset(Math.Max(0, top - 40));
            }
            catch (InvalidOperationException)
            {
                card.BringIntoView(); // not laid out yet
            }
            ShowMessage(Lang.T("Conflict {0} of {1}", next + 1, _conflictCards.Count));
        }

        /// <summary>Decides every conflict not decided yet the same way.</summary>
        public void DecideRest(MergeChoice choice)
        {
            if (Result == null) return;
            var left = Result.Conflicts.Where(c => c.Undecided).ToList();
            foreach (var c in left) c.Choice = choice;
            var offset = _scroll.VerticalOffset;
            Fill();
            _scroll.ScrollToVerticalOffset(offset);
            ShowMessage(Lang.T("{0} conflict(s) decided.", left.Count));
        }

        /// <summary>Decides one conflict (for the self-test).</summary>
        public void Decide(int conflict, MergeChoice choice, List<string> own = null)
        {
            var region = Result.Conflicts.ElementAt(conflict);
            region.Choice = choice;
            if (own != null) region.Own = own;
            var offset = _scroll.VerticalOffset;
            Fill();
            _scroll.ScrollToVerticalOffset(offset);
        }

        // ================================================================== saving

        /// <summary>Asks for a new file and saves the result there.</summary>
        private void SaveAs()
        {
            if (Result == null) return;
            var yours = _paths[1];
            var name = Path.GetFileNameWithoutExtension(yours) + Merge3.MergedSuffix + Path.GetExtension(yours);
            var path = Dialogs.SaveFile(this, "Save the merged file", name, "All files|*.*");
            if (path != null) SaveTo(path);
        }

        /// <summary>Saves the result over yours (keeping a .bak when that's on), after asking.</summary>
        private void SaveOverYours()
        {
            if (Result == null) return;
            var name = Path.GetFileName(_paths[1]);
            if (!SkipQuestions && !Dialogs.Confirm(this, Lang.T("Put the merged result in {0}?", name) + "\n\n" +
                    Lang.T(Settings.KeepBackup ? "The old one is kept as a .bak file next to it." : "The old one won't be kept (keeping .bak files is turned off in Settings).")))
                return;
            SaveTo(_paths[1]);
        }

        /// <summary>
        /// Saves the result to a file, in yours' encoding. Conflicts not decided yet are written with conflict marks, after
        /// asking. True when saved.
        /// </summary>
        public bool SaveTo(string path)
        {
            if (Result == null || string.IsNullOrEmpty(path)) return false;
            var undecided = Result.Undecided;
            if (undecided > 0 && !SkipQuestions &&
                !Dialogs.Confirm(this, Lang.T("{0} conflict(s) aren't decided yet. Save anyway, with conflict marks (<<<<<<< and >>>>>>>) where they are, to finish later?", undecided)))
                return false;
            try
            {
                var file = TextFile.Read(_paths[1]);
                var text = Result.Text(Path.GetFileName(_paths[1]), Path.GetFileName(_paths[2]));
                if (!file.CanEncode(text)) file.UseUtf8();
                file.SaveAs(path, text, Settings.KeepBackup && OutputPath == null);
                if (OutputPath != null && string.Equals(Path.GetFullPath(path), OutputPath, StringComparison.OrdinalIgnoreCase)) Finished = undecided == 0;
                ShowMessage(Lang.T("Saved {0}", Path.GetFileName(path)));
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException)
            {
                Dialogs.Error(this, Lang.T("The merged file couldn't be saved: {0}", ex.Message));
                return false;
            }
        }

        // ================================================================== state

        /// <summary>Turns buttons on or off and writes the counts.</summary>
        private void UpdateState()
        {
            foreach (var b in _needResult) b.IsEnabled = Result != null;
            if (Result == null)
            {
                _summary.Text = string.Empty;
                return;
            }
            var conflicts = Result.Conflicts.Count();
            var text = Lang.T("{0} change(s) taken by themselves", Result.TakenByThemselves) + "  ·  " +
                       (conflicts == 0 ? Lang.T("no conflicts") : Lang.T("{0} conflict(s), {1} to decide", conflicts, Result.Undecided));
            _summary.Text = text;
        }

        /// <summary>Shows a message in the status line.</summary>
        public void ShowMessage(string text)
        {
            _message.Text = text;
            _message.ToolTip = text;
        }

        /// <summary>Keys: Alt+Up/Down for conflicts, Ctrl+S to save, F5 to merge again.</summary>
        private void OnKey(object sender, KeyEventArgs e)
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            var shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            var alt = (Keyboard.Modifiers & ModifierKeys.Alt) != 0;
            if (alt && key == Key.Down) Step(1);
            else if (alt && key == Key.Up) Step(-1);
            else if (ctrl && key == Key.S && Result != null)
            {
                if (shift || OutputPath == null) SaveAs();
                else SaveTo(OutputPath);
            }
            else if (key == Key.F5) Merge();
            else return;
            e.Handled = true;
        }
    }
}
