using Alternet.UI;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Student_Exam_Simulator;

public partial class MainWindow
{
    private static void ReviewLabel(StackPanel root, string text, bool bold = false) =>
        Add(root, new Label { Text = text, WordWrap = true, AutoSize = true, IsBold = bold,
            HorizontalAlignment = HorizontalAlignment.Stretch, MarginBottom = 4 });

    private static string EventDescription(LogAnalysisEvent row) =>
        $"{row.Time} | {row.Source} | {row.Account} | {row.Message}" +
        (string.IsNullOrWhiteSpace(row.Raw) ? "" : $"\n{row.Raw}");

    private static void ReviewEvidence(StackPanel root, LogAnalysisData data)
    {
        ReviewLabel(root, "Evidence", true);
        TextPanel(root, string.Join("\n\n", data.Events.Select((row, i) =>
            $"Event {i + 1}: {EventDescription(row)}")), 210);
    }

    private ComboBox ReviewSelector(StackPanel root, string heading, string[] options,
        int selected, bool enabled, Action<int>? changed = null)
    {
        ReviewLabel(root, heading, true);
        var box = Add(root, new ComboBox { IsEditable = false, Width = 500, Enabled = enabled });
        box.Items.Add("Choose a response");
        foreach (string option in options) box.Items.Add(option);
        box.SelectedIndex = selected + 1;
        if (changed != null)
            box.SelectedItemChanged += (_, _) => { if (enabled) changed((box.SelectedIndex ?? 0) - 1); };
        return box;
    }

    private void ShowReviewPbq(StackPanel root, Question question, Response response)
    {
        var data = question.LogAnalysis!;
        var answer = response.ReviewAnswer;
        bool enabled = !response.AnswerRevealed;
        ReviewLabel(root, data.Title, true);
        if (!data.UsesQuestionScenario && !string.IsNullOrWhiteSpace(question.Stem) && !string.IsNullOrWhiteSpace(data.Ticket) &&
            !string.Equals(data.Ticket, question.Stem, StringComparison.Ordinal))
            ReviewLabel(root, data.Ticket);
        ReviewEvidence(root, data);
        if (!data.UsesQuestionScenario)
        {
            var incident = answer.IncidentFindings ??= new LogAnalysisAnswer();
            string[] accounts = data.Events.Select(row => row.Account.Trim()).Where(value => value.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            ReviewSelector(root, "Affected account", accounts, Array.IndexOf(accounts, incident.Account), enabled, index =>
            {
                incident.Account = index >= 0 ? accounts[index] : "";
                Save();
            });
            ShowReviewOrder(root, data.Events, incident.Timeline, "Reconstruct the incident timeline; leave unused positions blank.", enabled);
            ReviewLabel(root, "Select supporting evidence", true);
            foreach (var (row, i) in data.Events.Select((row, i) => (row, i)))
            {
                var check = Add(root, new CheckBox { Text = $"Event {i + 1}: {row.Time} | {row.Source}",
                    IsChecked = incident.Evidence.Contains(row.Id), Enabled = enabled });
                check.CheckedChanged += (_, _) =>
                {
                    if (!enabled) return;
                    if (check.IsChecked == true && !incident.Evidence.Contains(row.Id)) incident.Evidence.Add(row.Id);
                    else if (check.IsChecked != true) incident.Evidence.Remove(row.Id);
                    Save();
                };
            }
            for (int i = 0; i < data.Responses.Count; i++)
                ReviewLabel(root, $"Option {i + 1}. {data.Responses[i]}");
            ReviewSelector(root, "First response", data.Responses.Select((_, i) => $"Option {i + 1}").ToArray(),
                data.Responses.IndexOf(incident.Response), enabled, index =>
                {
                    incident.Response = index >= 0 ? data.Responses[index] : "";
                    Save();
                });
        }
        else if (data.IsVulnerabilityReview)
            ShowReviewOrder(root, data.Events.Where(LogAnalysisData.IsScanFinding).ToList(), answer.RankedFindings,
                "Rank every scan finding from highest to lowest priority.", enabled);

        if (data.ExamRubric == null) return;
        ReviewLabel(root, "Review decisions", true);
        bool orderChanged = false;
        foreach (var criterion in data.ExamRubric.Criteria)
        {
            if (!response.ReviewOptionOrders.TryGetValue(criterion.Id, out var ids) ||
                ids.Length != criterion.Choices.Count || !ids.ToHashSet().SetEquals(criterion.Choices.Select(choice => choice.Id)))
            {
                ids = criterion.Choices.Select(choice => choice.Id).ToArray();
                if (question.Shuffle) Random.Shared.Shuffle(ids);
                response.ReviewOptionOrders[criterion.Id] = ids;
                orderChanged = true;
            }
            var options = ids.Select(id => criterion.Choices.First(choice => choice.Id == id)).ToArray();
            ReviewLabel(root, criterion.Prompt, true);
            for (int i = 0; i < options.Length; i++)
                ReviewLabel(root, $"Option {i + 1}. {options[i].Text}");
            ReviewSelector(root, "Select an answer", options.Select((_, i) => $"Option {i + 1}").ToArray(),
                Array.FindIndex(options, option => option.Id == answer.Choices.GetValueOrDefault(criterion.Id)), enabled, index =>
                {
                    if (index >= 0) answer.Choices[criterion.Id] = options[index].Id;
                    else answer.Choices.Remove(criterion.Id);
                    Save();
                });
        }
        if (orderChanged) Save();
    }

    private void ShowReviewOrder(StackPanel root, List<LogAnalysisEvent> rows, List<string> ordered, string heading, bool enabled)
    {
        ReviewLabel(root, heading, true);
        var options = rows.Select(row => row.Caption).ToArray();
        var boxes = new List<ComboBox>();
        bool updating = false;
        for (int i = 0; i < rows.Count; i++)
        {
            int position = i;
            string? previous = ordered.ElementAtOrDefault(position);
            var box = ReviewSelector(root, $"Position {position + 1}", options,
                rows.FindIndex(row => row.Id == previous), enabled);
            boxes.Add(box);
            box.SelectedItemChanged += (_, _) =>
            {
                if (!enabled || updating) return;
                int selected = (box.SelectedIndex ?? 0) - 1;
                string id = selected >= 0 ? rows[selected].Id : "";
                while (ordered.Count <= position) ordered.Add("");
                int other = id.Length > 0 ? ordered.IndexOf(id) : -1;
                if (other >= 0 && other != position)
                {
                    ordered[other] = "";
                    updating = true;
                    try { boxes[other].SelectedIndex = 0; }
                    finally { updating = false; }
                }
                ordered[position] = id;
                while (ordered.Count > 0 && ordered[^1].Length == 0) ordered.RemoveAt(ordered.Count - 1);
                Save();
            };
        }
    }

    private static string ReviewPbqDetail(Question question, Response response)
    {
        var data = question.LogAnalysis!;
        var answer = response.ReviewAnswer;
        var lines = new List<string> { $"Score: {data.StudentEarned(answer)} / {data.StudentPoints}" };
        string Caption(string id) => data.Events.FirstOrDefault(row => row.Id == id)?.Caption ?? "Unanswered";
        string List(IEnumerable<string> ids) => string.Join("\n", ids.Select((id, index) => $"{index + 1}. {Caption(id)}"));
        string Show(string value) => string.IsNullOrWhiteSpace(value) ? "Unanswered" : value;
        if (!data.UsesQuestionScenario)
        {
            var incident = answer.IncidentFindings ?? new();
            lines.Add($"Affected account: {Show(incident.Account)}\nExpected: {data.Key.Account}");
            lines.Add($"Your timeline:\n{List(incident.Timeline)}\nExpected:\n{List(data.Key.Timeline)}");
            lines.Add($"Your evidence:\n{List(incident.Evidence)}\nExpected:\n{List(data.Key.Evidence)}");
            lines.Add($"First response: {Show(incident.Response)}\nExpected: {data.Key.Response}");
        }
        else if (data.IsVulnerabilityReview)
            lines.Add($"Your priority order:\n{List(answer.RankedFindings)}\nExpected:\n{List(data.Key.Timeline)}");

        if (data.ExamRubric != null)
            foreach (var criterion in data.ExamRubric.Criteria)
            {
                var selected = criterion.Choices.FirstOrDefault(choice => choice.Id == answer.Choices.GetValueOrDefault(criterion.Id));
                string accepted = string.Join("\n", criterion.Choices.Where(choice =>
                    choice.Concept.Equals(criterion.AcceptedConcept, StringComparison.OrdinalIgnoreCase)).Select(choice => choice.Text));
                lines.Add($"{criterion.Prompt}\nYour answer: {selected?.Text ?? "Unanswered"}\nAccepted answers:\n{accepted}");
            }
        if (!string.IsNullOrWhiteSpace(question.Explanation)) lines.Add(question.Explanation);
        return string.Join("\n\n", lines);
    }
}
