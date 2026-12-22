using Alternet.UI;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Xml.Linq;

namespace Student_Exam_Simulator;

public partial class MainWindow : Window
{
    private StudentState state = new();
    private bool canSave = true;
    private Exam? currentExam;
    private Attempt? active;
    private Label? clock;
    private readonly Timer timer = new() { Interval = 500 };
    private StackPanel? page;
    private AbstractControl? screenHost;
    private static string UiFont => OperatingSystem.IsWindows() ? "Segoe UI" : "sans-serif";
    private static readonly Alternet.Drawing.Color Ink = Alternet.Drawing.Color.FromArgb(31, 20, 69);
    private static readonly Alternet.Drawing.Color Lavender = Alternet.Drawing.Color.FromArgb(226, 217, 251);
    private static readonly Alternet.Drawing.Color Teal = Alternet.Drawing.Color.FromArgb(0, 119, 112);

    public MainWindow()
    {
        InitializeComponent();
        Title = "CertExam Studio — Student Edition";
        Width = 1260;
        MinWidth = 980;
        Height = 785;
        try { state = StudentState.Load(); }
        catch (Exception ex)
        {
            canSave = false;
            MessageBox.Show($"Saved sessions could not be loaded. Restart after restoring the history file.\n\n{ex.Message}", "Student Edition");
        }
        timer.Tick += (_, _) => Guard(UpdateClock);
        Library();
    }

    private StackPanel Screen(string title, string? subtitle = null, bool branded = true, bool scrollable = false, StackPanel? footer = null, bool fill = false)
    {
        clock = null;
        timer.Stop();
        if (screenHost != null)
        {
            Children.Remove(screenHost);
            screenHost.Dispose();
        }
        page = new StackPanel { Margin = new(20), Font = new Alternet.Drawing.Font(UiFont, 11) };
        if (fill || scrollable || footer != null)
        {
            Layout = LayoutStyle.Dock;
            var viewer = scrollable ? ScrollViewer.CreateWithChild(page) : null;
            AbstractControl body = viewer is null ? page : viewer;
            body.Dock = DockStyle.Fill;
            if (footer == null)
            {
                screenHost = body;
            }
            else
            {
                var shell = new Panel { Layout = LayoutStyle.None, Dock = DockStyle.Fill };
                body.Dock = DockStyle.None;
                Add(shell, body);
                Add(shell, footer);
                void ArrangeFooter()
                {
                    var size = shell.ClientSize;
                    float footerHeight = Math.Min(size.Height, footer.MinHeight.GetValueOrDefault());
                    float bodyHeight = size.Height - footerHeight;
                    var bodyBounds = new Alternet.Drawing.RectD(0, 0, size.Width, bodyHeight);
                    var footerBounds = new Alternet.Drawing.RectD(0, bodyHeight, size.Width, footerHeight);
                    if (!body.Bounds.Equals(bodyBounds)) body.Bounds = bodyBounds;
                    if (!footer.Bounds.Equals(footerBounds)) footer.Bounds = footerBounds;
                }
                shell.SizeChanged += (_, _) => ArrangeFooter();
                Defer(() => { if (ReferenceEquals(screenHost, shell)) ArrangeFooter(); });
                screenHost = shell;
            }
            if (viewer != null)
            {
                var content = page;
                void FitContentWidth()
                {
                    // Leave room for the vertical scrollbar when the form overflows.
                    float width = viewer.Bounds.Width - 20;
                    if (width > 0 && content.MinWidth != width)
                        content.MinWidth = width;
                }
                viewer.SizeChanged += (_, _) => FitContentWidth();
                viewer.HandleCreated += (_, _) => FitContentWidth();
            }
        }
        else
        {
            Layout = LayoutStyle.Vertical;
            screenHost = page;
        }
        Children.Add(screenHost);
        if (!branded) return page;
        var brand = Add(page, new Panel { Height = 80, Padding = new(10), Layout = LayoutStyle.Vertical,
            ParentBackColor = false, BackColor = Alternet.Drawing.Color.FromArgb(47, 38, 110) });
        Add(brand, new Label { Text = "CertExam Studio", Height = 34, ParentFont = false,
            Font = new Alternet.Drawing.Font(UiFont, 21, Alternet.Drawing.FontStyle.Bold),
            ParentBackColor = false, ParentForeColor = false, IsTransparent = false,
            BackColor = Alternet.Drawing.Color.FromArgb(47, 38, 110), ForeColor = Alternet.Drawing.Color.White });
        Add(brand, new Label { Text = "Student Edition", Height = 25, ParentFont = false,
            Font = new Alternet.Drawing.Font(UiFont, 13), ParentForeColor = false,
            ForeColor = Alternet.Drawing.Color.FromArgb(232, 224, 252) });
        Add(page, new Label { Text = title, Height = 38, MarginTop = 10, MarginBottom = 6,
            ParentFont = false, Font = new Alternet.Drawing.Font(UiFont, 19, Alternet.Drawing.FontStyle.Bold),
            ParentForeColor = false, ForeColor = Ink });
        if (subtitle != null) Add(page, new Label { Text = subtitle, MarginBottom = 10 });
        return page;
    }

    private static T Add<T>(AbstractControl parent, T child) where T : AbstractControl
    {
        parent.Children.Add(child);
        return child;
    }

    private static StackPanel Row(AbstractControl parent) =>
        Add(parent, new StackPanel { IsHorizontal = true, MarginTop = 8, MarginBottom = 8 });

    private static Button Action(AbstractControl parent, string text, Action invoke, bool enabled = true)
    {
        var button = new Button { Text = text, Enabled = enabled, MarginRight = 8 };
        if (text is "Start exam" or "Continue" or "Set up exam" or "Add exam…" or "Resume")
        {
            button.Height = 35;

            // Keep native Windows hover and focus painting on the same renderer.
            if (!OperatingSystem.IsWindows())
            {
                button.UseVisualStyleBackColor = false;
                button.ParentBackColor = false;
                button.ParentForeColor = false;
                button.BackColor = text is "Add exam…" or "Resume" ? Teal
                    : Alternet.Drawing.Color.FromArgb(65, 48, 152);
                button.ForeColor = Alternet.Drawing.Color.White;
            }
        }
        button.Click += (_, _) => Defer(invoke);
        return Add(parent, button);
    }

    private static TextBox TextPanel(AbstractControl parent, string text, int height) =>
        Add(parent, new TextBox { Multiline = true, ReadOnly = true, Text = text, Height = height, MarginBottom = 8 });

    private bool Save()
    {
        if (!canSave) return false;
        try { state.Save(); return true; }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Could not save student data");
            return false;
        }
    }

    private static void Confirm(string text, string title, Action accept, Action? cancel = null) =>
        MessageBox.Show(text, title, MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button2,
            result => { if (result.Result == DialogResult.Yes) Defer(accept); else if (cancel != null) Defer(cancel); });

    // Let native control callbacks unwind before a dialog or page is disposed.
    private static void Defer(Action action) => App.InvokeIdle(() => Guard(action));

    private static void Guard(Action action)
    {
        try { action(); }
        catch (Exception ex) { Program.Log(ex); MessageBox.Show(ex.Message, "Student Edition"); }
    }

    private void PickExam(Action<string> accept)
    {
        var picker = new OpenFileDialog { Filter = "CertExam Designer files (*.cesx)|*.cesx" };
        picker.ShowAsync(this, accepted => Defer(() =>
        {
            using (picker)
                if (accepted && picker.FileName is { } file) accept(Path.GetFullPath(file));
        }));
    }

    private bool RememberProfile(string candidate)
    {
        string previous = state.ActiveProfile;
        var profiles = state.Profiles.ToList();
        state.SelectProfile(candidate);
        if (Save()) return true;
        state.ActiveProfile = previous;
        state.Profiles = profiles;
        return false;
    }

    private void Profiles(string? selectedPath)
    {
        var root = Screen("Student profiles", "Save a candidate name for future exams or open a saved profile.");
        var list = Add(root, new ListBox { Height = 180 });
        foreach (var name in state.Profiles) list.Items.Add(name);
        list.SelectedIndex = state.Profiles.IndexOf(state.ActiveProfile);
        var row = Row(root);
        Action(row, "Open profile", () =>
        {
            int index = list.SelectedIndex;
            if (index >= 0 && index < state.Profiles.Count && RememberProfile(state.Profiles[index]))
                Library(selectedPath);
        }, state.Profiles.Count > 0);
        Add(root, new Label { Text = "New candidate name", MarginTop = 12 });
        var nameField = Add(root, new TextBox { Width = 420, HorizontalAlignment = HorizontalAlignment.Left });
        var actions = Row(root);
        Action(actions, "Save and open profile", () =>
        {
            if (RememberProfile(nameField.Text)) Library(selectedPath);
        });
        Action(actions, "Back to library", () => Library(selectedPath));
    }

    private void Library(string? selectedPath = null, Exam? loaded = null)
    {
        var paths = state.Library.ToArray();
        var exams = paths.Select((path, id) =>
        {
            Exam? exam = null;
            try { exam = path == selectedPath && loaded != null ? loaded : Exam.Read(path); }
            catch (Exception error) { Program.Log(error); }
            return new
            {
                id,
                name = exam == null ? $"{Path.GetFileName(path)} (unavailable)" : $"{exam.Number}  {exam.Title}".Trim(),
                file = Path.GetFileName(path),
                sets = exam?.PracticeSets.Count,
                count = exam?.Questions.Count,
                time = exam?.TimeLimit,
                score = exam?.PassingScore,
                available = exam != null
            };
        }).ToArray();
        var recent = state.Attempts.Where(item => item.Finished == null)
            .OrderByDescending(item => item.Started).FirstOrDefault(item =>
                string.Equals(item.Candidate, state.ActiveProfile, StringComparison.OrdinalIgnoreCase));
        var data = new
        {
            exams,
            selected = Array.IndexOf(paths, selectedPath),
            saved = recent == null ? null : $"{recent.ExamTitle} · {recent.Scope}",
            profile = state.ActiveProfile,
            canSave
        };
        using var source = typeof(MainWindow).Assembly.GetManifestResourceStream("ExamLibrary.html") ??
            throw new InvalidDataException("The library display is missing.");
        using var reader = new StreamReader(source);
        string html = reader.ReadToEnd().Replace("__LIBRARY_DATA__", System.Text.Json.JsonSerializer.Serialize(data));

        var root = Screen("Exam library", branded: false);
        root.Margin = new(0);
        Layout = LayoutStyle.Dock;
        root.Dock = DockStyle.Fill;
        root.Layout = LayoutStyle.Dock;
        var browser = new WebBrowser("about:blank") { Dock = DockStyle.Fill, ContextMenuEnabled = false };
        bool loadingEmbeddedDocument = false;
        browser.Navigating += (_, args) =>
        {
            string url = args.Url?.ToString() ?? "";
            if (url == "about:blank") return;
            if (loadingEmbeddedDocument && url.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase))
            {
                loadingEmbeddedDocument = false;
                return;
            }
            args.Cancel = true;
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != "certexam.invalid")
                return;
            var parts = uri.AbsolutePath.Trim('/').Split('/');
            if (parts.Length != 2 || !int.TryParse(parts[1], out int index)) return;
            Defer(() =>
            {
                if (!ReferenceEquals(page, root)) return;
                string? path = index >= 0 && index < paths.Length ? paths[index] : null;
                LibraryAction(parts[0], path, recent);
            });
        };
        bool ready = false;
        browser.Loaded += (_, _) =>
        {
            if (ready) return;
            ready = true;
            Defer(() =>
            {
                if (!ReferenceEquals(page, root)) return;
                loadingEmbeddedDocument = browser.IsEdgeBackend;
                browser.NavigateToString(html, "about:blank");
            });
        };
        Add(root, browser);
    }

    private void LibraryAction(string action, string? path, Attempt? recent)
    {
        switch (action)
        {
            case "history": History(false); break;
            case "sessions": History(true); break;
            case "profiles" when canSave: Profiles(path); break;
            case "resume" when canSave && recent != null: Resume(recent); break;
            case "setup" when canSave && path != null: Setup(path); break;
            case "properties" when path != null: Properties(path); break;
            case "add" when canSave:
                PickExam(file =>
                {
                    var exam = Exam.Read(file);
                    if (!state.Library.Contains(file))
                    {
                        state.Library.Add(file);
                        if (!Save()) { state.Library.Remove(file); return; }
                    }
                    Library(file, exam);
                });
                break;
            case "change" when canSave && path != null:
                PickExam(file =>
                {
                    if (file == path) return;
                    var exam = Exam.Read(file);
                    if (state.Library.Contains(file)) throw new InvalidOperationException("This exam is already in the library.");
                    int index = state.Library.IndexOf(path);
                    state.Library[index] = file;
                    if (Save()) Library(file, exam);
                    else state.Library[index] = path;
                });
                break;
            case "remove" when canSave && path != null:
                int removed = state.Library.IndexOf(path);
                if (removed < 0) break;
                state.Library.RemoveAt(removed);
                if (Save()) Library();
                else state.Library.Insert(removed, path);
                break;
        }
    }

    private void Properties(string path)
    {
        var exam = Exam.Read(path);
        var file = new FileInfo(path);
        var root = Screen("Exam properties", exam.Title);
        TextPanel(root, $"Exam number  {exam.Number}\nVersion  {exam.Version}\nTime limit  {exam.TimeLimit} minutes\nPassing score  {exam.PassingScore} / 1,000\n\n" +
            $"Practice sets  {exam.PracticeSets.Count}\nQuestions  {exam.Questions.Count}\nSections  {exam.Sections.Count}\nPBQs  {exam.Questions.Count(q => q.IsPbq)}\n\n" +
            $"File  {file.FullName}\nSize  {file.Length:N0} bytes\nCreated  {file.CreationTime:g}\nModified  {file.LastWriteTime:g}", 385);
        var row = Row(root);
        Action(row, "Back to library", () => Library(path));
        Action(row, "Copy path", () => Clipboard.SetText(path));
    }

    private sealed record SetupOptions(int Source, int Set, int[] Objectives, string Count,
        string First, string Last, bool Training, bool Timed, string Minutes, string Misses);

    private void Setup(string path, Attempt? previous = null, int[]? retake = null, SetupOptions? options = null)
    {
        var exam = Exam.Read(path);
        if (previous != null && previous.Fingerprint != exam.Fingerprint)
            throw new InvalidDataException("The exam file changed after this attempt. Open the original version to retake it.");
        var root = Screen("Set up exam", exam.Title, scrollable: true);
        Add(root, new Label { Text = "Candidate name" });
        var name = Add(root, new TextBox { Text = previous?.Candidate ?? state.ActiveProfile,
            Width = 480, HorizontalAlignment = HorizontalAlignment.Left });
        var questionIndexes = Enumerable.Range(0, exam.Questions.Count).ToArray();
        var objectiveCounts = exam.Questions.SelectMany(q => q.ObjectiveIds.Distinct(StringComparer.OrdinalIgnoreCase))
            .ToLookup(id => id, StringComparer.OrdinalIgnoreCase);
        var objectives = exam.Objectives.Where(o => !o.IsParent && objectiveCounts.Contains(o.Id))
            .OrderBy(o => o.SortKey).ToArray();

        Add(root, new Label { Text = "Question source", IsBold = true, MarginTop = 12 });
        var settings = Add(root, new StackPanel { MarginTop = 8 });
        var sources = new List<XRadioButton>();
        int sourceIndex = options?.Source ?? 0;
        void AddSource(AbstractControl parent, string label)
        {
            sources.Add(Add(parent, new XRadioButton { Text = label, AutoUncheckSiblings = false }));
        }

        var practiceRow = Add(settings, new StackPanel { IsHorizontal = true, MarginBottom = 6 });
        if (retake == null) AddSource(practiceRow, "Practice set");
        else Add(practiceRow, new Label { Text = "Selected questions from prior attempt" });
        var sets = Add(practiceRow, new ComboBox { IsEditable = false, Width = 480, MarginLeft = 12 });

        foreach (var set in exam.PracticeSets) sets.Items.Add(set.Title);
        if (exam.PracticeSets.Count == 0) sets.Items.Add("All questions");
        sets.SelectedIndex = options?.Set ?? 0;

        if (retake == null) AddSource(settings, "Take questions from selected exam objectives");
        var objectivePanel = Add(settings, new StackPanel { MarginLeft = 22 });
        Add(objectivePanel, new Label { Text = objectives.Length == 0
            ? "This exam has no questions mapped to objectives."
            : "Select one or more objectives" });
        var objectiveList = Add(objectivePanel, new ListBox { Height = 108, Width = 690, HorizontalAlignment = HorizontalAlignment.Left, SelectionMode = SelectionMode.MultiSimple });
        foreach (var objective in objectives)
            objectiveList.Items.Add($"{objective.Label} ({objectiveCounts[objective.Id].Count()})");
        if (options != null)
            foreach (int index in options.Objectives) objectiveList.SetSelected(index, true);

        var objectiveActions = Add(objectivePanel, new StackPanel { IsHorizontal = true, MarginTop = 4 });
        Action(objectiveActions, "Select all", objectiveList.SelectAll);
        Action(objectiveActions, "Deselect all", () =>
        {
            foreach (int index in objectiveList.SelectedIndices.ToArray()) objectiveList.SetSelected(index, false);
        });

        var randomPanel = Add(settings, new StackPanel { IsHorizontal = true, MarginTop = 6 });
        if (retake == null) AddSource(randomPanel, "Take");
        var count = Add(randomPanel, new TextBox { Width = 85, MarginLeft = 8, MarginRight = 8,
            Text = options?.Count ?? Math.Min(10, exam.Questions.Count).ToString() });
        Add(randomPanel, new Label { Text = "random questions from the exam" });

        var rangePanel = Add(settings, new StackPanel { IsHorizontal = true, MarginTop = 6 });
        if (retake == null) AddSource(rangePanel, "Take question range from");
        var first = Add(rangePanel, new TextBox { Width = 85, MarginLeft = 8, MarginRight = 8, Text = options?.First ?? "1" });
        Add(rangePanel, new Label { Text = "to" });
        var last = Add(rangePanel, new TextBox { Width = 85, MarginLeft = 8, Text = options?.Last ?? exam.Questions.Count.ToString() });

        var missedPanel = Add(settings, new StackPanel { IsHorizontal = true, MarginTop = 6 });
        if (retake == null) AddSource(missedPanel, "Take questions I answered incorrectly");
        var misses = Add(missedPanel, new TextBox { Width = 85, MarginLeft = 8, MarginRight = 8, Text = options?.Misses ?? "1" });
        Add(missedPanel, new Label { Text = "or more times" });

        objectivePanel.Visible = randomPanel.Visible = rangePanel.Visible = missedPanel.Visible = retake == null;
        sets.Visible = retake == null;
        void ShowSource()
        {
            sets.Enabled = sourceIndex == 0;
            objectivePanel.Enabled = sourceIndex == 1;
            count.Enabled = sourceIndex == 2;
            first.Enabled = last.Enabled = sourceIndex == 3;
            misses.Enabled = sourceIndex == 4;
        }

        for (int i = 0; i < sources.Count; i++)
        {
            int index = i;
            var radio = sources[i];
            radio.IsChecked = index == sourceIndex;
            radio.CheckedChanged += (_, _) =>
            {
                if (radio.IsChecked != true || index == sourceIndex) return;
                int former = sourceIndex;
                sourceIndex = index;
                sources[former].IsChecked = false;
                ShowSource();
            };
        }
        ShowSource();

        var coached = Add(root, new CheckBox { Text = "Training mode (show answers and explanations during practice)",
            MarginTop = 12, IsChecked = options?.Training ?? (retake != null) });
        Add(root, new Label { Text = "Timer", IsBold = true, MarginTop = 12 });
        var timerRow = Row(root);
        var timed = Add(timerRow, new CheckBox { Text = "Timer on", Width = 130, IsChecked = options?.Timed ?? (retake == null) });
        Add(timerRow, new Label { Text = "Time limit (minutes)", Width = 170 });
        var minutes = Add(timerRow, new TextBox { Width = 85, Text = options?.Minutes ?? exam.Minutes.ToString(), Enabled = timed.IsChecked == true });
        timed.CheckedChanged += (_, _) => minutes.Enabled = timed.IsChecked == true;
        var row = Row(root);
        Action(row, "Back to library", () => Library(path));
        Action(row, "Continue", () => Guard(() =>
        {
            int selectedSet = sets.SelectedIndex ?? 0;
            var selectedObjectives = objectiveList.SelectedIndices.ToArray();
            var draft = new SetupOptions(sourceIndex, selectedSet, selectedObjectives, count.Text,
                first.Text, last.Text, coached.IsChecked == true, timed.IsChecked == true, minutes.Text, misses.Text);
            int? timeLimit = draft.Timed ? ReadSetupNumber(draft.Minutes, "Time limit", 1, 1440) : null;
            int requested = 0;
            string scope = "All questions";
            int[] items = questionIndexes;
            if (retake != null)
            {
                items = retake;
                scope = "Focused retake";
            }
            else if (sourceIndex == 0 && exam.PracticeSets.Count > 0)
            {
                var set = exam.PracticeSets[selectedSet];
                scope = set.Title;
                items = questionIndexes.Where(i => exam.Questions[i].PracticeSetId == set.Id).ToArray();
            }
            else if (sourceIndex == 1)
            {
                if (selectedObjectives.Length == 0)
                    throw new InvalidDataException(objectives.Length == 0 ? "This exam has no mapped objectives." : "Select at least one exam objective.");
                var ids = selectedObjectives.Select(i => objectives[i].Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
                scope = selectedObjectives.Length == 1
                    ? objectives[selectedObjectives[0]].Title : $"{selectedObjectives.Length} selected objectives";
                items = questionIndexes.Where(i => exam.Questions[i].ObjectiveIds.Any(ids.Contains)).ToArray();
            }
            else if (sourceIndex == 2)
            {
                requested = ReadSetupNumber(draft.Count, "Question count", 1, questionIndexes.Length);
                scope = $"{requested} random questions";
                items = questionIndexes.Where(i => exam.Questions[i].Supported).ToArray();
            }
            else if (sourceIndex == 3)
            {
                int start = ReadSetupNumber(draft.First, "First question", 1, questionIndexes.Length);
                int end = ReadSetupNumber(draft.Last, "Last question", start, questionIndexes.Length);
                scope = $"Questions {start}–{end}";
                items = questionIndexes[(start - 1)..end];
            }
            else if (sourceIndex == 4)
            {
                int minimum = ReadSetupNumber(draft.Misses, "Miss count", 1, int.MaxValue);
                string candidate = name.Text.Trim();
                var missed = state.Attempts.Where(a => a.Finished.HasValue && a.Fingerprint == exam.Fingerprint
                        && string.Equals(a.Candidate, candidate, StringComparison.OrdinalIgnoreCase))
                    .SelectMany(a => a.Items.Where((_, i) => i < a.Earned.Length && i < a.Points.Length
                        && i < a.Complete.Length && a.Complete[i] && a.Earned[i] < a.Points[i]))
                    .ToLookup(i => i);
                items = questionIndexes.Where(i => missed[i].Count() >= minimum).ToArray();
                if (items.Length == 0) throw new InvalidDataException("No previously missed questions match this candidate and miss count.");
                scope = "Previously missed questions";
            }
            if (items.Length == 0) throw new InvalidDataException("The selected source has no supported questions.");
            int unsupported = items.Count(i => !exam.Questions[i].Supported);
            if (unsupported == items.Length) throw new InvalidDataException("This selection has no supported questions in this build.");
            if (unsupported > 0 && !draft.Training)
                throw new InvalidDataException($"{unsupported} questions use unsupported content. Choose another selection or use Training mode.");
            items = items.Where(i => exam.Questions[i].Supported).ToArray();
            if (requested > 0)
            {
                if (requested > items.Length) throw new InvalidDataException($"Only {items.Length} supported questions are available for this draw.");
                Random.Shared.Shuffle(items);
                items = items[..requested];
            }
            if (!RememberProfile(name.Text)) return;

            var attempt = new Attempt { Path = path, ExamTitle = exam.Title, ExamNumber = exam.Number, ExamTemplate = exam.ExamTemplate, Scope = scope,
                Candidate = state.ActiveProfile, Coached = draft.Training, Fingerprint = exam.Fingerprint,
                Threshold = exam.Threshold, Items = items, Responses = items.Select(_ => new Response()).ToArray(),
                ChoiceOrder = items.Select(index =>
                {
                    var q = exam.Questions[index];
                    var order = Enumerable.Range(0, q.Choices.Length).Where(q.HasChoice).ToArray();
                    if (q.Shuffle) Random.Shared.Shuffle(order);
                    return order;
                }).ToArray() };
            var intro = Screen("Ready to start?", $"{exam.Title}  ·  {attempt.Scope}", scrollable: true);
            var facts = Add(intro, new Panel { Height = 58, MinHeight = 58, Padding = new(14),
                Layout = LayoutStyle.Vertical, ParentBackColor = false,
                BackColor = Alternet.Drawing.Color.FromArgb(231, 226, 250) });
            string questionCount = items.Length == 1 ? "1 question" : $"{items.Length} questions";
            string durationText = timeLimit is int limit ? $"{limit} minutes" : "Untimed";
            Add(facts, new Label { IsBold = true,
                Text = $"{questionCount}   ·   {durationText}   ·   {attempt.Threshold} / 1,000 to pass" });

            Add(intro, new Label { Text = "Attempt details", IsBold = true, MarginTop = 16, MarginBottom = 6 });
            Add(intro, new Label { Text = $"Candidate   {attempt.Candidate}", MarginBottom = 4 });
            Add(intro, new Label { Text = $"Mode   {(attempt.Coached ? "Training" : "Mock exam")}" });

            Add(intro, new Label { Text = "Before you start", IsBold = true, MarginTop = 16, MarginBottom = 6 });
            if (attempt.Coached)
                Add(intro, new Label { Text = "Answers and explanations are available during practice.", MarginBottom = 4 });
            Add(intro, new Label { Text = "You can flag questions and return to them from Review.", MarginBottom = 4 });
            if (timeLimit.HasValue)
            {
                Add(intro, new Label { Text = "The timer starts when you select Start exam.", MarginBottom = 4 });
                Add(intro, new Label { Text = "When time expires, the simulator submits your saved answers.", MarginBottom = 4 });
            }
            Add(intro, new Label { Text = "Your practice score appears after submission.", MarginBottom = 4 });
            if (unsupported > 0)
                Add(intro, new Label { Text = $"{unsupported} unsupported questions were excluded from this training session." });

            var launch = Row(intro);
            Action(launch, "Back to setup", () => Setup(path, previous, retake, draft));
            Action(launch, "Start exam", () =>
            {
                attempt.Started = DateTimeOffset.UtcNow;
                if (timeLimit is int duration) attempt.Deadline = attempt.Started.AddMinutes(duration);
                state.Attempts.Add(attempt);
                if (!Save()) { state.Attempts.Remove(attempt); return; }
                currentExam = exam;
                active = attempt;
                Player();
            });
            InsetScreenContent(intro);
        }));
        InsetScreenContent(root);
    }

    private static void InsetScreenContent(StackPanel root)
    {
        // The first child is the full-width brand banner.
        foreach (var control in root.Children.Skip(1))
        {
            control.MarginLeft = 20;
            control.MarginRight = 20;
        }
    }

    private static int ReadSetupNumber(string text, string label, int min, int max)
    {
        if (max < min) throw new InvalidDataException("The selected source has no questions.");
        if (!int.TryParse(text, out int value) || value < min || value > max)
            throw new InvalidDataException($"{label} must be a whole number from {min} to {max}.");
        return value;
    }

    private void UpdateClock()
    {
        if (active?.Deadline is not { } deadline || active.Finished != null) return;
        var remaining = deadline - DateTimeOffset.UtcNow;
        if (remaining <= TimeSpan.Zero) { timer.Stop(); Finish(); }
        else if (clock != null)
        {
            string time = $"Time remaining  {(int)remaining.TotalMinutes:00}:{remaining.Seconds:00}";
            if (clock.Text != time) clock.Text = time;
        }
    }

    private void WatchClock(StackPanel root)
    {
        if (active?.Deadline == null) return;
        clock = Add(root, new Label());
        timer.Start();
        UpdateClock();
    }

    private void Player(bool focusAnswer = false)
    {
        var attempt = active!;
        var exam = currentExam!;
        int index = attempt.Current;
        var q = exam.Questions[attempt.Items[index]];
        var response = attempt.Responses[index];
        bool nativeQuestion = q.IsMatrix || q.IsSequencing || q.LogAnalysis != null;
        bool browserNavigation = OperatingSystem.IsWindows() && !nativeQuestion;
        var footer = browserNavigation ? null : new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MinHeight = 66,
            Padding = new(20, 0, 20, 0),
            ParentBackColor = false,
            BackColor = Alternet.Drawing.Color.FromArgb(246, 245, 250)
        };
        var root = Screen($"Question {index + 1} of {attempt.Items.Length}", $"{exam.Title}  ·  {attempt.Scope}",
            branded: nativeQuestion, scrollable: nativeQuestion, footer: footer, fill: browserNavigation);
        root.ParentBackColor = false;
        root.BackColor = Alternet.Drawing.Color.White;
        string? score = attempt.Coached ? TrainingScore(attempt, exam) : null;
        var navigation = new List<(string Id, string Text, Action Run, bool Enabled)>();
        if (nativeQuestion)
        {
            if (score != null) Add(root, new Label { Text = score, IsBold = true, MarginBottom = 8 });
            ShowQuestion(root, q, attempt.ChoiceOrder[index]);
            ExhibitButtons(root, q);
        }
        if (q.LogAnalysis != null) ShowReviewPbq(root, q, response);
        if (q.IsSequencing) ShowSequence(root, q.Sequence!, response);
        if (q.IsMatrix)
        {
            foreach (var pair in q.Matrix!.Correct.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                MatrixQuestion.TryCell(pair.Key, out int matrixRow, out int column);
                var line = Row(root);
                Add(line, new Label { Text = $"{q.Matrix.Rows[matrixRow]}  /  {q.Matrix.Columns[column]}", Width = 550 });
                var options = Add(line, new ComboBox { IsEditable = false, Width = 250 });
                options.Items.Add("Choose a response");
                foreach (string option in q.Matrix.OptionsFor(column)) options.Items.Add(option);
                options.SelectedIndex = response.Cells.TryGetValue(pair.Key, out int choice) ? choice + 1 : 0;
                options.Enabled = !response.AnswerRevealed;
                options.SelectedItemChanged += (_, _) =>
                {
                    if (response.AnswerRevealed) return;
                    int chosen = options.SelectedIndex ?? 0;
                    if (chosen == 0) response.Cells.Remove(pair.Key);
                    else response.Cells[pair.Key] = chosen - 1;
                    Save();
                };
            }
        }
        if (nativeQuestion)
        {
            var flag = Add(root, new CheckBox { Text = "Flag for review", IsChecked = response.Flagged });
            flag.CheckedChanged += (_, _) => { response.Flagged = flag.IsChecked == true; Save(); };
            if (response.AnswerRevealed)
            {
                Add(root, new Label { Text = "Answer and explanation", IsBold = true, MarginTop = 12 });
                Add(root, new Label { Text = AnswerDetail(attempt, exam, index), WordWrap = true, AutoSize = true });
                if (focusAnswer && screenHost!.Children.OfType<ScrollViewer>().FirstOrDefault() is { } scroll)
                    Defer(() => { if (ReferenceEquals(page, root)) scroll.DoActionScrollToLastLine(); });
            }
            InsetScreenContent(root);
        }
        navigation.Add(("previous", "Previous", () => Navigate(index - 1), index > 0));
        bool hasNext = index + 1 < attempt.Items.Length;
        navigation.Add(("next", "Next", () =>
        {
            if (!attempt.Coached)
            {
                Navigate(index + 1);
                return;
            }

            bool lockAnswer = !response.AnswerRevealed && (response.Choices.Count > 0 || response.Cells.Count > 0 || response.SequencePositions.Count > 0 || LogAnalysisData.HasStudentResponse(response.ReviewAnswer));
            bool showFeedback = lockAnswer && q.Earned(response) < q.Points;
            if (lockAnswer) response.AnswerRevealed = true;
            if (!showFeedback && hasNext) attempt.Current++;
            if (!Save())
            {
                attempt.Current = index;
                if (lockAnswer) response.AnswerRevealed = false;
                return;
            }
            if (showFeedback) Player(focusAnswer: true);
            else if (hasNext) Player();
            else Review(attempt);
        }, hasNext || attempt.Coached));
        navigation.Add(("review", "Review", () => Review(attempt), true));
        navigation.Add(("save-exit", "Save and exit", () => { if (Save()) { active = null; Library(); } }, true));
        if (attempt.Coached) navigation.Add(("answer", response.AnswerRevealed ? "Answer shown" : "Show answer", () =>
        {
            response.AnswerRevealed = true;
            if (Save()) Player(focusAnswer: true);
            else response.AnswerRevealed = false;
        }, !response.AnswerRevealed));
        if (!nativeQuestion)
            ShowChoicePage(root, q, attempt.ChoiceOrder[index], response,
                $"Question {index + 1} of {attempt.Items.Length}", $"{exam.Title}  ·  {attempt.Scope}", score, focusAnswer,
                browserNavigation ? navigation : null, attempt.Deadline);
        if (footer != null)
        {
            var bar = Row(footer);
            foreach (var action in navigation)
                Action(bar, action.Text, action.Run, action.Enabled);
            WatchClock(footer);
        }
        else if (attempt.Deadline != null)
        {
            timer.Start();
            UpdateClock();
        }
    }

    private void ShowSequence(StackPanel root, SequenceQuestion sequence, Response response)
    {
        Add(root, new Label { Text = "Choose one step for each position. Selecting a step already placed moves it.", WordWrap = true });
        var selectors = new List<ComboBox>();
        bool updating = false;

        for (int position = 0; position < sequence.Steps.Count; position++)
        {
            int slot = position;
            var row = Row(root);
            Add(row, new Label { Text = $"Position {slot + 1}", Width = 105 });
            var selector = Add(row, new ComboBox { IsEditable = false, Width = 440, Enabled = !response.AnswerRevealed });
            selectors.Add(selector);
            selector.Items.Add("Choose a step");
            foreach (var step in sequence.Steps) selector.Items.Add(step.Text);
            selector.SelectedIndex = sequence.Steps.FindIndex(step => step.Id == response.SequencePositions.GetValueOrDefault(slot)) + 1;
            selector.SelectedItemChanged += (_, _) =>
            {
                if (updating || response.AnswerRevealed) return;
                int selected = selector.SelectedIndex ?? 0;
                if (selected <= 0) response.SequencePositions.Remove(slot);
                else
                {
                    string id = sequence.Steps[selected - 1].Id;
                    int previous = response.SequencePositions.FirstOrDefault(entry => entry.Value == id, new(-1, "")).Key;
                    if (previous >= 0 && previous != slot)
                    {
                        response.SequencePositions.Remove(previous);
                        updating = true;
                        try { selectors[previous].SelectedIndex = 0; }
                        finally { updating = false; }
                    }
                    response.SequencePositions[slot] = id;
                }
                Save();
            };
        }
    }

    private void ShowChoicePage(StackPanel root, Question question, int[] order, Response response, string title,
        string subtitle, string? score, bool focusAnswer,
        IReadOnlyList<(string Id, string Text, Action Run, bool Enabled)>? navigation, DateTimeOffset? deadline)
    {
        root.Margin = new(0);
        root.Layout = LayoutStyle.Dock;
        var html = new StringBuilder();
        if (navigation != null)
            html.Append("<div class='question-screen'>");
        html.Append("<header><strong>CertExam Studio</strong><br>Student Edition</header><main><h1>")
            .Append(System.Net.WebUtility.HtmlEncode(title)).Append("</h1><p>")
            .Append(System.Net.WebUtility.HtmlEncode(subtitle)).Append("</p>");
        if (score != null) html.Append("<p class='training-score'>").Append(System.Net.WebUtility.HtmlEncode(score)).Append("</p>");
        html.Append(QuestionHtml.Fragment(question.StemRich, question.Stem));
        string inputType = question.MultipleSelect ? "checkbox" : "radio";
        html.Append("<fieldset><legend>Select an answer</legend>");
        for (int i = 0; i < order.Length; i++)
        {
            int original = order[i];
            string feedback = response.AnswerRevealed && question.Correct.Contains(original) ? " correct"
                : response.AnswerRevealed && response.Choices.Contains(original) ? " incorrect" : "";
            html.Append($"<label class='choice{feedback}'><input type='{inputType}' name='response' value='{original}'");
            if (response.Choices.Contains(original)) html.Append(" checked");
            if (response.AnswerRevealed) html.Append(" disabled");
            html.Append(" onchange='send(\"choice/\"+this.value+\"/\"+(this.checked?1:0))'>")
                .Append($"<div><b>{ChoiceLetter(i)}.</b> ")
                .Append(QuestionHtml.Fragment(question.RichChoice(original), question.Choices[original]))
                .Append("</div></label>");
        }
        html.Append("</fieldset><label><input type='checkbox'");
        if (response.Flagged) html.Append(" checked");
        html.Append(" onchange='send(\"flag/\"+(this.checked?1:0))'> Flag for review</label>");
        for (int i = 0; i < question.Exhibits.Count; i++)
            html.Append($" <a href='https://certexam.invalid/exhibit/{i}'>View exhibit {i + 1}</a>");
        if (response.AnswerRevealed)
        {
            string Letters(IEnumerable<int> answers) => string.Join(", ",
                order.Select((original, i) => (original, i)).Where(x => answers.Contains(x.original))
                    .Select(x => ChoiceLetter(x.i)));
            string selected = Letters(response.Choices);
            html.Append("<section class='answer-panel' id='answer'><h2>Answer and explanation</h2><p><strong>Your answer</strong> ")
                .Append(selected.Length == 0 ? "Unanswered" : selected)
                .Append("</p><p><strong>Correct answer</strong> ").Append(Letters(question.Correct))
                .Append("</p><div class='explanation'>")
                .Append(QuestionHtml.Fragment(question.ExplanationRich, string.IsNullOrWhiteSpace(question.Explanation)
                    ? "No explanation was provided." : question.Explanation))
                .Append("</div></section>");
        }
        html.Append("</main>");
        if (navigation != null)
        {
            html.Append("<nav aria-label='Question navigation'>");
            foreach (var action in navigation)
            {
                html.Append($"<button type='button' onclick='send(\"action/{action.Id}\")'");
                if (!action.Enabled) html.Append(" disabled");
                html.Append('>').Append(System.Net.WebUtility.HtmlEncode(action.Text)).Append("</button>");
            }
            if (deadline is { } end)
            {
                html.Append($"<span id='clock' data-deadline='{end.ToUnixTimeMilliseconds()}'></span>");
                html.Append("""
                    <script>
                    (function(){
                      var clock=document.getElementById('clock');
                      function update(){
                        var seconds=Math.max(0,Math.floor((Number(clock.getAttribute('data-deadline'))-Date.now())/1000));
                        var minutes=Math.floor(seconds/60);
                        var label='Time remaining  '+(minutes<10?'0':'')+minutes+':'+('0'+seconds%60).slice(-2);
                        if(clock.textContent!==label) clock.textContent=label;
                      }
                      update();
                      setInterval(update,500);
                    }());
                    </script>
                    """);
            }
            html.Append("</nav></div>");
        }
        html.Append("<script>function send(path){window.location.href='https://certexam.invalid/'+path;}</script>");

        string document = QuestionHtml.Page(html.ToString(), interactive: true);
        var browser = new WebBrowser("about:blank") { Dock = DockStyle.Fill, HasBorder = false, ContextMenuEnabled = false };
        bool loadingEmbeddedDocument = false;
        browser.Navigating += (_, args) =>
        {
            string url = args.Url?.ToString() ?? "";
            if (url == "about:blank") return;
            if (loadingEmbeddedDocument && url.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase))
            {
                loadingEmbeddedDocument = false;
                return;
            }
            args.Cancel = true;
            if (!ReferenceEquals(page, root) || !Uri.TryCreate(url, UriKind.Absolute, out var uri)) return;
            if (uri.Host != "certexam.invalid")
            {
                if (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                    Defer(() =>
                    {
                        if (!ReferenceEquals(page, root)) return;
                        try
                        {
                            using var process = System.Diagnostics.Process.Start(
                                new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
                        }
                        catch (Exception error) { Program.Log(error); }
                    });
                return;
            }
            if (uri.Scheme != Uri.UriSchemeHttps) return;
            string[] parts = uri.AbsolutePath.Trim('/').Split('/');
            if (navigation != null && parts.Length == 2 && parts[0] == "action")
            {
                foreach (var action in navigation)
                {
                    if (!action.Enabled || action.Id != parts[1]) continue;
                    Defer(() => { if (ReferenceEquals(page, root)) action.Run(); });
                    break;
                }
            }
            else if (!response.AnswerRevealed && parts.Length == 3 && parts[0] == "choice" && int.TryParse(parts[1], out int index)
                && order.Contains(index) && parts[2] is "0" or "1")
            {
                if (!question.MultipleSelect) response.Choices.Clear();
                if (parts[2] == "1") response.Choices.Add(index);
                else response.Choices.Remove(index);
                Save();
            }
            else if (parts.Length == 2 && parts[0] == "flag" && parts[1] is "0" or "1")
            {
                response.Flagged = parts[1] == "1";
                Save();
            }
            else if (parts.Length == 2 && parts[0] == "exhibit" && int.TryParse(parts[1], out int exhibit)
                && exhibit >= 0 && exhibit < question.Exhibits.Count)
                Defer(() => { if (ReferenceEquals(page, root)) OpenExhibit(question.Exhibits[exhibit]); });
        };
        if (focusAnswer) browser.Loaded += (_, _) =>
        {
            browser.RunScriptAsync("var answer=document.getElementById('answer');if(answer)answer.scrollIntoView();", null);
        };
        bool initialized = false;
        browser.Loaded += (_, _) =>
        {
            if (initialized) return;
            initialized = true;
            Defer(() =>
            {
                if (!ReferenceEquals(page, root)) return;
                loadingEmbeddedDocument = browser.IsEdgeBackend;
                browser.NavigateToString(document, "about:blank");
            });
        };
        Add(root, browser);
    }

    private static string TrainingScore(Attempt attempt, Exam exam)
    {
        int earned = 0;
        int available = 0;
        for (int i = 0; i < attempt.Items.Length; i++)
        {
            var question = exam.Questions[attempt.Items[i]];
            available += question.Points;
            if (attempt.Responses[i].AnswerRevealed)
                earned += question.Earned(attempt.Responses[i]);
        }
        int score = available == 0 ? 0 : (int)Math.Floor(1000m * earned / available);
        return $"Current score  {score:N0} / 1,000   ·   {attempt.Threshold:N0} to pass";
    }

    private static string ChoiceLetter(int index) => ((char)('A' + index)).ToString();

    private void ShowQuestion(StackPanel root, Question question, int[] order, bool review = false)
    {
        bool showChoices = !question.IsMatrix && !question.IsSequencing && question.LogAnalysis == null && (review || order.Any(i => QuestionHtml.HasContent(question.RichChoice(i))));
        if (!QuestionHtml.HasContent(question.StemRich) && !showChoices)
        {
            Add(root, new Label
            {
                Text = question.LogAnalysis is { } reviewData ? reviewData.ScenarioFor(question.Stem) : question.Stem,
                WordWrap = true,
                AutoSize = true,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MarginBottom = 12
            });
            return;
        }

        string body = QuestionHtml.Fragment(question.StemRich, question.Stem);
        if (showChoices)
        {
            for (int i = 0; i < order.Length; i++)
            {
                int original = order[i];
                body += $"<div style='margin-top:.45em'><strong>{ChoiceLetter(i)}.</strong> " +
                    QuestionHtml.Fragment(question.RichChoice(original), question.Choices[original]) + "</div>";
            }
        }
        string html = QuestionHtml.Page(body);
        int documentHeight = body.Contains("<img", StringComparison.Ordinal) ? 425 : showChoices ? 305 : 160;
        var documentPane = Add(root, new Panel
        {
            Height = documentHeight,
            MinHeight = documentHeight,
            Layout = LayoutStyle.Dock
        });
        var viewer = new WebBrowser("about:blank") { Dock = DockStyle.Fill, ContextMenuEnabled = false, HasBorder = false };
        bool initialized = false;
        viewer.Loaded += (_, _) =>
        {
            if (initialized) return;
            initialized = true;
            Defer(() =>
            {
                if (ReferenceEquals(page, root)) viewer.NavigateToString(html, "about:blank");
            });
        };
        Add(documentPane, viewer);
    }

    private void ExhibitButtons(StackPanel root, Question question)
    {
        if (question.Exhibits is not { Count: > 0 }) return;
        var strip = Row(root);
        foreach (var (exhibit, index) in question.Exhibits.Select((value, index) => (value, index)))
            Action(strip, $"View exhibit {index + 1}", () => OpenExhibit(exhibit));
    }

    private void OpenExhibit(QuestionExhibit exhibit)
    {
        using var stream = new MemoryStream(exhibit.Content, writable: false);
        var bitmap = new Alternet.Drawing.Bitmap(stream);
        var dialog = new Window { Title = string.IsNullOrWhiteSpace(exhibit.Name) ? "Question exhibit" : exhibit.Name,
            Width = 900, Height = 690, Layout = LayoutStyle.Vertical };
        var root = Add(dialog, new StackPanel { Margin = new(12) });
        var image = Add(root, new PictureBox { Image = bitmap, Height = 560 });
        image.ImageStretch = true;
        Action(Row(root), "Close", () => dialog.Close());
        dialog.ShowDialogAsync(this, _ => Defer(() => { dialog.Dispose(); bitmap.Dispose(); }));
    }

    private void Navigate(int index)
    {
        active!.Current = index;
        if (Save()) Player();
    }

    private static string AnswerDetail(Attempt attempt, Exam exam, int i)
    {
        var q = exam.Questions[attempt.Items[i]];
        var response = attempt.Responses[i];
        if (q.LogAnalysis != null) return ReviewPbqDetail(q, response);
        if (q.IsSequencing)
        {
            var sequence = q.Sequence!;
            var lines = sequence.SolutionOrder.Select((id, position) =>
                $"{position + 1}. Your answer  {sequence.TextFor(response.SequencePositions.GetValueOrDefault(position))}  ·  Expected  {sequence.TextFor(id)}");
            return string.Join("\n", lines) + $"\n\n{q.Explanation}";
        }
        if (q.IsMatrix)
        {
            var lines = q.Matrix!.Correct.Select(pair =>
            {
                MatrixQuestion.TryCell(pair.Key, out int row, out int column);
                var options = q.Matrix.OptionsFor(column);
                string selected = response.Cells.TryGetValue(pair.Key, out int choice) ? options[choice] : "Unanswered";
                return $"{q.Matrix.Rows[row]} / {q.Matrix.Columns[column]}\nYour answer  {selected}  ·  Expected  {options[pair.Value]}";
            });
            return string.Join("\n\n", lines) + $"\n\n{q.Explanation}";
        }
        return $"Your answer  {(response.Choices.Count == 0 ? "Unanswered" : string.Join(", ", response.Choices.Select(j => q.Choices[j])))}\n" +
            $"Expected answer  {string.Join(", ", q.Correct.Select(j => q.Choices[j]))}\n\n{q.Explanation}";
    }

    private void Review(Attempt attempt, int filter = 0)
    {
        bool completed = attempt.Finished != null;
        var exam = completed ? null : currentExam!;
        var root = Screen(completed ? "Review attempt" : "Review before submission", $"{attempt.ExamTitle}  ·  {attempt.Scope}");
        var filters = Row(root);
        Action(filters, "All", () => Review(attempt));
        Action(filters, "Incomplete", () => Review(attempt, 1));
        Action(filters, "Flagged", () => Review(attempt, 2));
        if (completed && attempt.Coached) Action(filters, "Incorrect", () => Review(attempt, 3));
        bool Complete(int i) => completed ? attempt.Complete[i] : exam!.Questions[attempt.Items[i]].Complete(attempt.Responses[i]);
        var indexes = Enumerable.Range(0, attempt.Items.Length).Where(i => filter switch
        {
            1 => !Complete(i), 2 => attempt.Responses[i].Flagged,
            3 => attempt.Earned[i] < attempt.Points[i], _ => true
        }).ToArray();
        var list = Add(root, new ListBox { Height = 275 });
        foreach (int i in indexes)
        {
            string status = Complete(i) ? "Answered" : "Incomplete";
            if (completed && attempt.Coached) status += $"  ·  {attempt.Earned[i]}/{attempt.Points[i]} points";
            if (attempt.Responses[i].Flagged) status += "  ·  Flagged";
            list.Items.Add($"Question {i + 1}    {status}");
        }
        var bar = Row(root);
        if (!completed)
        {
            Action(bar, "Back to question", () => Player());
            Action(bar, "Save and exit", () => { if (Save()) { active = null; Library(); } });
            Action(bar, "Submit exam…", () => Confirm(
                $"Submit this attempt? {Enumerable.Range(0, attempt.Items.Length).Count(i => !Complete(i))} questions are incomplete.",
                "Submit exam", Finish));
            WatchClock(root);
        }
        else
        {
            Action(bar, "Back to history", () => History(false));
            Action(bar, "Score report", () => Report(attempt));
        }
        list.SelectedIndexChanged += (_, _) =>
        {
            int selected = list.SelectedIndex;
            if (selected < 0 || selected >= indexes.Length) return;
            if (!completed) Defer(() => Navigate(indexes[selected]));
            else if (attempt.Coached) Defer(() => ReviewQuestion(attempt, indexes, selected, filter));
        };
    }

    private void ReviewQuestion(Attempt attempt, int[] indexes, int selected, int filter)
    {
        var exam = Exam.Read(attempt.Path);
        if (exam.Fingerprint != attempt.Fingerprint) throw new InvalidDataException("Open the original exam version to review this question.");
        int i = indexes[selected];
        var q = exam.Questions[attempt.Items[i]];
        var root = Screen($"Question {i + 1}  ·  {attempt.Earned[i]}/{attempt.Points[i]} points", attempt.ExamTitle);
        ShowQuestion(root, q, attempt.ChoiceOrder[i], review: true);
        ExhibitButtons(root, q);
        if (q.LogAnalysis is { } reviewData)
        {
            if (!reviewData.UsesQuestionScenario && !string.IsNullOrWhiteSpace(q.Stem) && reviewData.Ticket != q.Stem)
                ReviewLabel(root, reviewData.Ticket);
            ReviewEvidence(root, reviewData);
        }
        TextPanel(root, AnswerDetail(attempt, exam, i), 190);
        var row = Row(root);
        Action(row, "Back to review", () => Review(attempt, filter));
        Action(row, "Previous", () => Guard(() => ReviewQuestion(attempt, indexes, selected - 1, filter)), selected > 0);
        Action(row, "Next", () => Guard(() => ReviewQuestion(attempt, indexes, selected + 1, filter)), selected + 1 < indexes.Length);
    }

    private void Finish()
    {
        if (active is not { Finished: null } attempt) return;
        attempt.Grade(currentExam!, DateTimeOffset.UtcNow);
        if (!Save()) { attempt.Finished = null; timer.Stop(); return; }
        active = null;
        Report(attempt);
    }

    private static string ReportText(Attempt attempt) =>
        $"Practice Score Report\n{attempt.ExamTitle} — {attempt.Scope}\nCandidate  {attempt.Candidate}\n" +
        $"Completed  {attempt.Finished?.LocalDateTime:g}\nElapsed  {attempt.Finished - attempt.Started:g}\n\n" +
        $"{attempt.Result}\nScore earned  {attempt.Score} / 1,000\nRequired passing score  {attempt.Threshold} / 1,000\n" +
        $"Points earned  {attempt.Earned.Sum()} / {attempt.Points.Sum()}\n\nSimulated practice score" +
        (attempt.SkillAreas.Length == 0 ? "\n\nSkill-area breakdown unavailable." :
            "\n\nSkill-area performance\n" + string.Join("\n", attempt.SkillAreas.Select(area =>
                $"{area.Name}  {area.Earned} / {area.Available} practice points")));

    private void Report(Attempt attempt)
    {
        var footer = new StackPanel { MinHeight = 58, Padding = new(20, 0, 20, 0) };
        var root = Screen("Practice Score Report", branded: false, footer: footer);
        root.Margin = new(0);
        root.Layout = LayoutStyle.Dock;
        var browser = new WebBrowser("about:blank") { Dock = DockStyle.Fill, HasBorder = false, ContextMenuEnabled = false };
        bool initialized = false;
        browser.Loaded += (_, _) =>
        {
            if (initialized) return;
            initialized = true;
            Defer(() => { if (ReferenceEquals(page, root)) browser.NavigateToString(ScoreReportHtml.Render(attempt), "about:blank"); });
        };
        Add(root, browser);
        var bar = Row(footer);
        Action(bar, "Back to library", () => Library());
        Action(bar, "Review", () => Review(attempt));
        Action(bar, "Save report as…", () => SaveFile("Rich Text Format (*.rtf)|*.rtf", "practice-report.rtf",
            path => File.WriteAllText(path, Rtf(ReportText(attempt)), Encoding.ASCII)));
    }

    private void Resume(Attempt attempt)
    {
        var exam = Exam.Read(attempt.Path);
        if (exam.Fingerprint != attempt.Fingerprint) throw new InvalidDataException("The exam file changed. Restore the original version to resume.");
        active = attempt;
        currentExam = exam;
        if (attempt.Deadline <= DateTimeOffset.UtcNow) Finish();
        else Player();
    }

    private void SavedSessions()
    {
        var attempts = state.Attempts.Where(item => item.Finished == null)
            .OrderByDescending(item => item.Started).ToArray();
        var root = Screen("Saved sessions", branded: false, fill: true);
        root.Margin = new(0);
        root.Layout = LayoutStyle.Dock;
        var html = new StringBuilder("<main><h1>Saved sessions</h1>");
        html.Append("<button onclick=\"send('library')\">Back to library</button> ")
            .Append("<button onclick=\"send('history')\">Completed attempts</button>");
        if (attempts.Length == 0) html.Append("<p>No saved sessions.</p>");
        else html.Append("<p>Ctrl-click to select individual sessions or Shift-click to select a range.</p>");
        html.Append("<div id='sessions' role='listbox' aria-label='Saved sessions' aria-multiselectable='true'>");
        for (int i = 0; i < attempts.Length; i++)
            html.Append($"<div role='option' tabindex='0' aria-selected='false' data-index='{i}'>")
                .Append(System.Net.WebUtility.HtmlEncode(attempts[i].ToString())).Append("</div>");
        html.Append("</div><p><button id='resume' onclick=\"send('resume')\" disabled>Resume</button> ")
            .Append("<button id='delete' onclick=\"send('delete')\" disabled>Delete selected sessions…</button></p></main>");
        html.Append("""
            <style>
            #sessions{max-height:310px;overflow:auto}
            #sessions [role=option]{padding:8px;border-bottom:1px solid #ddd;cursor:pointer;user-select:none}
            #sessions [aria-selected=true]{background:#e2d9fb;color:#1f1445}
            </style>
            <script>
            const rows=Array.from(document.querySelectorAll('#sessions [role=option]'));
            const selected=new Set();
            let anchor=null;
            function select(index, control, shift) {
              if (shift && anchor!==null) {
                if (!control) selected.clear();
                for (let i=Math.min(anchor,index);i<=Math.max(anchor,index);i++) selected.add(i);
              } else {
                if (!control) selected.clear();
                if (selected.has(index)) selected.delete(index); else selected.add(index);
                anchor=index;
              }
              rows.forEach((row,i)=>row.setAttribute('aria-selected',String(selected.has(i))));
              document.getElementById('resume').disabled=!canSave||selected.size!==1;
              document.getElementById('delete').disabled=!canSave||selected.size===0;
            }
            rows.forEach((row,index)=>{
              row.onclick=event=>select(index,event.ctrlKey,event.shiftKey);
              row.onkeydown=event=>{
                if (event.key===' '||event.key==='Enter') {
                  event.preventDefault();
                  select(index,event.ctrlKey,event.shiftKey);
                } else if (event.key==='ArrowDown'||event.key==='ArrowUp') {
                  event.preventDefault();
                  const next=Math.max(0,Math.min(rows.length-1,index+(event.key==='ArrowDown'?1:-1)));
                  rows[next].focus();
                  if (!event.ctrlKey||event.shiftKey) select(next,event.ctrlKey,event.shiftKey);
                }
              };
            });
            function send(action) {
              window.location.href='https://certexam.invalid/'+action+'/'+Array.from(selected).join(',');
            }
            if (rows.length) select(0,false,false);
            </script>
            """.Insert(0, canSave ? "<script>const canSave=true;</script>" : "<script>const canSave=false;</script>"));

        string document = QuestionHtml.Page(html.ToString(), interactive: true);
        var browser = new WebBrowser("about:blank") { Dock = DockStyle.Fill, ContextMenuEnabled = false };
        bool loading = false;
        browser.Navigating += (_, args) =>
        {
            string url = args.Url?.ToString() ?? "";
            if (url == "about:blank") return;
            if (loading && url.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase))
            {
                loading = false;
                return;
            }
            args.Cancel = true;
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                uri.Scheme != "https" || uri.Host != "certexam.invalid") return;
            string[] parts = uri.AbsolutePath.Trim('/').Split('/');
            Defer(() =>
            {
                if (!ReferenceEquals(page, root)) return;
                if (parts[0] == "library") { Library(); return; }
                if (parts[0] == "history") { History(false); return; }
                if (!canSave || parts.Length != 2 || parts[0] is not ("resume" or "delete")) return;
                var selected = new HashSet<Attempt>();
                foreach (string value in parts[1].Split(','))
                {
                    if (!int.TryParse(value, out int index) || index < 0 || index >= attempts.Length) return;
                    selected.Add(attempts[index]);
                }
                if (parts[0] == "resume" && selected.Count == 1) Resume(selected.Single());
                else if (parts[0] == "delete") DeleteSavedSessions(root, selected);
            });
        };
        bool ready = false;
        browser.Loaded += (_, _) =>
        {
            if (ready) return;
            ready = true;
            Defer(() =>
            {
                if (!ReferenceEquals(page, root)) return;
                loading = browser.IsEdgeBackend;
                browser.NavigateToString(document, "about:blank");
            });
        };
        Add(root, browser);
    }

    private void DeleteSavedSessions(StackPanel root, HashSet<Attempt> selected)
    {
        string prompt = selected.Count == 1
            ? $"Permanently delete the saved session for {selected.Single().ExamTitle} · {selected.Single().Scope}?"
            : $"Permanently delete the {selected.Count} selected saved sessions?";
        Confirm(prompt + " Progress and answers for the selected sessions will be lost.",
            "Delete saved sessions", () =>
            {
                if (!canSave || !ReferenceEquals(page, root)) return;
                var original = state.Attempts;
                var remaining = original.Where(item => item.Finished != null || !selected.Contains(item)).ToList();
                if (remaining.Count == original.Count) return;
                state.Attempts = remaining;
                if (Save()) SavedSessions();
                else state.Attempts = original;
            });
    }

    private void History(bool saved)
    {
        if (saved) { SavedSessions(); return; }
        var root = Screen("Attempt history");
        var tabs = Row(root);
        Action(tabs, "Back to library", () => Library());
        Action(tabs, "Completed attempts", () => History(false), false);
        Action(tabs, "Saved sessions", SavedSessions);
        var list = Add(root, new ListBox { Height = 310 });
        var attempts = state.Attempts.Where(a => a.Finished != null)
            .OrderByDescending(a => a.Finished).ToArray();
        foreach (var item in attempts) list.Items.Add(item.ToString());
        if (attempts.Length > 0) list.SelectedIndex = 0;
        Attempt? Selected() => list.SelectedIndex is int i && i >= 0 && i < attempts.Length ? attempts[i] : null;
        var bar = Row(root);
        Action(bar, "View score report", () => { if (Selected() is { } item) Report(item); }, attempts.Length > 0);
        Action(bar, "Review", () => { if (Selected() is { } item) Review(item); }, attempts.Length > 0);
        Action(bar, "Export history…", () => SaveFile("CSV (*.csv)|*.csv|Text (*.txt)|*.txt|XML (*.xml)|*.xml", "attempt-history.csv",
            path => ExportHistory(path, attempts)), attempts.Length > 0);
        Action(bar, "Clear history…", () => Confirm(
            $"Permanently delete all {attempts.Length} completed attempts and their score reports? This action cannot be undone.",
            "Clear history", () =>
            {
                var original = state.Attempts;
                state.Attempts = original.Where(item => item.Finished == null).ToList();
                if (Save()) History(false);
                else state.Attempts = original;
            }), canSave && attempts.Length > 0);
        var retake = Add(root, new ComboBox { IsEditable = false });
        void UpdateRetake()
        {
            retake.Items.Clear();
            retake.Items.Add("Retake…");
            if (Selected() is { } item)
            {
                retake.Items.Add($"Incorrect questions ({Subset(item, 1).Length})");
                retake.Items.Add($"Incomplete questions ({Subset(item, 2).Length})");
                retake.Items.Add($"Flagged questions ({Subset(item, 3).Length})");
            }
            retake.SelectedIndex = 0;
        }
        retake.SelectedItemChanged += (_, _) =>
        {
            if (!canSave || retake.SelectedIndex is not int option || option <= 0 || Selected() is not { } item) return;
            int[] subset = Subset(item, option);
            retake.SelectedIndex = 0;
            if (subset.Length != 0) Defer(() => Setup(item.Path, item, subset));
        };
        list.SelectedIndexChanged += (_, _) => UpdateRetake();
        UpdateRetake();
    }

    private static int[] Subset(Attempt attempt, int option) =>
        Enumerable.Range(0, attempt.Items.Length).Where(i => option switch
        {
            1 => attempt.Complete[i] && attempt.Earned[i] < attempt.Points[i],
            2 => !attempt.Complete[i],
            3 => attempt.Responses[i].Flagged,
            _ => false
        }).Select(i => attempt.Items[i]).ToArray();

    private void SaveFile(string filter, string suggested, Action<string> write)
    {
        var picker = new SaveFileDialog { Filter = filter, FileName = suggested };
        picker.ShowAsync(this, accepted => Defer(() =>
        {
            using (picker)
                if (accepted && picker.FileName is { } file)
                    write(Path.HasExtension(file) ? file :
                        file + (suggested.EndsWith(".rtf", StringComparison.OrdinalIgnoreCase) ? ".rtf" :
                            picker.FilterIndex switch { 2 => ".txt", 3 => ".xml", _ => ".csv" }));
        }));
    }

    private static void ExportHistory(string path, Attempt[] attempts)
    {
        string[] headers = ["Completed", "Candidate", "Exam", "PracticeSet", "Score", "PassingScore", "Result"];
        var rows = attempts.Select(item => new[] { item.Finished!.Value.ToString("O"), item.Candidate, item.ExamTitle,
            item.Scope, item.Score.ToString(), item.Threshold.ToString(), item.Result }).ToArray();
        if (Path.GetExtension(path).Equals(".xml", StringComparison.OrdinalIgnoreCase))
        {
            new XElement("AttemptHistory", rows.Select(row => new XElement("Attempt",
                headers.Zip(row, (header, value) => new XElement(header, value))))).Save(path);
            return;
        }
        if (Path.GetExtension(path).Equals(".txt", StringComparison.OrdinalIgnoreCase))
        {
            File.WriteAllText(path, string.Join("\n\n", attempts.Select(ReportText)));
            return;
        }
        static string Csv(string value)
        {
            string trimmed = value.TrimStart();
            if (trimmed.Length > 0 && "=+-@".Contains(trimmed[0])) value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
        File.WriteAllLines(path, rows.Prepend(headers).Select(row => string.Join(",", row.Select(Csv))));
    }

    private static string Rtf(string text)
    {
        var output = new StringBuilder("{\\rtf1\\ansi\\uc1 ");
        foreach (char c in text)
        {
            if (c == '\n') output.Append("\\par ");
            else if (c is '\\' or '{' or '}') output.Append('\\').Append(c);
            else if (c > 127) output.Append("\\u").Append(unchecked((short)c)).Append('?');
            else if (c != '\r') output.Append(c);
        }
        return output.Append('}').ToString();
    }
}

































