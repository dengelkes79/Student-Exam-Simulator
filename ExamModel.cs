using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace Student_Exam_Simulator;

internal sealed record ExamSet(string Id, string Title)
{
    public override string ToString() => Title;
}

internal sealed record Objective(string Id, string Section, string Title)
{
    public string Code { get; init; } = "";
    internal string Number => !string.IsNullOrWhiteSpace(Code) ? Code.Trim() :
        System.Text.RegularExpressions.Regex.Match(Title, @"^\d+(?:\.\d+)+(?=\s|$)").Value;
    internal bool IsParent => System.Text.RegularExpressions.Regex.IsMatch(Number, @"^\d+\.0$") ||
        string.Equals(Section.Trim(), Title.Trim(), StringComparison.OrdinalIgnoreCase);
    internal string Label => Number.Length == 0 || Title.Equals(Number, StringComparison.Ordinal) ||
        Title.StartsWith(Number + " ", StringComparison.Ordinal) ? Title : $"{Number} {Title}";
    internal (int Domain, int Sub, string Name) SortKey
    {
        get
        {
            var parts = Number.Split('.');
            return (int.TryParse(parts[0], out int domain) ? domain : int.MaxValue,
                parts.Length > 1 && int.TryParse(parts[1], out int sub) ? sub : int.MaxValue, Label);
        }
    }
}
internal sealed record SkillArea(string Name, int Earned, int Available);

internal sealed class Exam
{
    public string Title { get; set; } = "";
    public string Number { get; set; } = "";
    public string Version { get; set; } = "";
    public string ExamTemplate { get; set; } = "automatic";
    public string PassingScore { get; set; } = "";
    public string TimeLimit { get; set; } = "";
    public List<ExamSet> PracticeSets { get; set; } = new();
    public List<Objective> Objectives { get; set; } = new();
    public List<JsonElement> Sections { get; set; } = new();
    public List<Question> Questions { get; set; } = new();
    public string Fingerprint { get; private set; } = "";

    internal int Minutes => int.TryParse(TimeLimit, out int value) && value is > 0 and <= 1440
        ? value : throw new InvalidDataException("The exam needs a time limit between 1 and 1,440 minutes.");
    internal int Threshold => int.TryParse(PassingScore, out int value) && value is > 0 and <= 1000
        ? value : throw new InvalidDataException("The practice passing score must be between 1 and 1,000.");

    internal static Exam Read(string path)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder {
            DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT schema_version, payload FROM exam_document WHERE id = 1";
        using var result = command.ExecuteReader();
        if (!result.Read() || result.GetInt32(0) is < 1 or > 5)
            throw new InvalidDataException("Unsupported CertExam Designer file.");
        string payload = result.GetString(1);
        var exam = JsonSerializer.Deserialize<Exam>(payload) ?? throw new InvalidDataException("Empty exam.");
        if (exam.Questions == null || exam.Questions.Count == 0)
            throw new InvalidDataException("This exam has no questions.");
        exam.Fingerprint = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(payload)));
        return exam;
    }
}

internal sealed class Question
{
    public List<string> ObjectiveIds { get; set; } = new();
    public string? PracticeSetId { get; set; }
    public string? CaseStudyId { get; set; }
    public string Stem { get; set; } = "";
    public string Explanation { get; set; } = "";
    public string[] Choices { get; set; } = [];
    public int[] Correct { get; set; } = [];
    public bool MultipleSelect { get; set; }
    public bool Shuffle { get; set; }
    public bool IsMatrix { get; set; }
    public MatrixQuestion? Matrix { get; set; }
    public LogAnalysisData? LogAnalysis { get; set; }
    public List<QuestionExhibit> Exhibits { get; set; } = new();
    public byte[] StemRich { get; set; } = [];
    public byte[] ExplanationRich { get; set; } = [];

    public byte[][] ChoiceRich { get; set; } = [];
    public bool IsSelectPlace { get; set; }
    public bool IsDropdown { get; set; }
    public bool IsNetworkTopology { get; set; }
    public bool IsCommandLine { get; set; }
    public bool IsFreeText { get; set; }
    public bool IsSequencing { get; set; }
    public SequenceQuestion? Sequence { get; set; }
    public bool IsHotArea { get; set; }

    internal bool IsPbq => IsMatrix || IsSelectPlace || IsDropdown || IsNetworkTopology || IsCommandLine ||
        IsFreeText || IsSequencing || IsHotArea || LogAnalysis != null;
    internal bool Supported => CaseStudyId is null or "" &&
        (Exhibits == null || Exhibits.All(exhibit => exhibit?.IsImage == true)) &&
        (LogAnalysis != null ? LogAnalysis.StudentSupported : IsSequencing ? Sequence?.Valid == true && !IsMatrix : IsMatrix ? Matrix?.Valid == true : !IsPbq && Choices is { Length: >= 2 } &&
            Correct is { Length: > 0 } && (MultipleSelect || Correct.Length == 1) &&
            Correct.All(index => index >= 0 && index < Choices.Length && HasChoice(index)) &&
            Enumerable.Range(0, Choices.Length).Count(HasChoice) >= 2 &&
            (!string.IsNullOrWhiteSpace(Stem) || QuestionHtml.HasContent(StemRich)));
    internal byte[]? RichChoice(int index) => ChoiceRich != null && index < ChoiceRich.Length ? ChoiceRich[index] : null;
    internal bool HasChoice(int index) => !string.IsNullOrWhiteSpace(Choices[index]) || QuestionHtml.HasContent(RichChoice(index));

    internal int Points => LogAnalysis?.StudentPoints ?? (IsMatrix ? Matrix!.Correct.Count : 1);
    internal bool Complete(Response response) => LogAnalysis != null
        ? LogAnalysis.StudentComplete(response.ReviewAnswer)
        : IsSequencing
        ? Sequence!.Matches(response.SequencePositions, requireCorrectOrder: false)
        : IsMatrix
        ? Matrix!.Correct.Keys.All(response.Cells.ContainsKey)
        : response.Choices.Count > 0;
    internal int Earned(Response response) => LogAnalysis != null
        ? LogAnalysis.StudentEarned(response.ReviewAnswer)
        : IsSequencing
        ? (Sequence!.Matches(response.SequencePositions, requireCorrectOrder: true) ? 1 : 0)
        : IsMatrix
        ? Matrix!.Correct.Count(pair => response.Cells.TryGetValue(pair.Key, out int value) && value == pair.Value)
        : response.Choices.SetEquals(Correct) ? 1 : 0;
}

internal sealed class QuestionExhibit
{
    public string Name { get; set; } = "";
    public string MediaType { get; set; } = "";
    public byte[] Content { get; set; } = [];

    internal bool IsImage => Content is { Length: >= 8 } && MediaType.ToLowerInvariant() switch
    {
        "image/png" => Content.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
        "image/jpeg" => Content[0] == 255 && Content[1] == 216 && Content[2] == 255,
        _ => false
    };
}

internal sealed class MatrixQuestion
{
    public List<string> Rows { get; set; } = new();
    public List<string> Columns { get; set; } = new();
    public List<string> Options { get; set; } = new();
    public Dictionary<int, List<string>> ColumnOptions { get; set; } = new();
    public Dictionary<string, int> Correct { get; set; } = new();

    internal List<string> OptionsFor(int column) => ColumnOptions.GetValueOrDefault(column) is { Count: >= 2 } pool ? pool : Options;
    internal bool Valid => Rows.Count > 0 && Columns.Count > 0 && Correct.Count > 0 &&
        Correct.All(pair => TryCell(pair.Key, out int row, out int column) && row < Rows.Count &&
            column < Columns.Count && pair.Value >= 0 && pair.Value < OptionsFor(column).Count);

    internal static bool TryCell(string key, out int row, out int column)
    {
        row = column = -1;
        var parts = key.Split(':');
        return parts.Length == 2 && int.TryParse(parts[0], out row) && int.TryParse(parts[1], out column) &&
            row >= 0 && column >= 0;
    }
}

internal sealed class SequenceQuestion
{
    public List<SequenceStep> Steps { get; set; } = new();
    public List<string> SolutionOrder { get; set; } = new();

    internal bool Valid => Steps is { Count: >= 2 } && SolutionOrder?.Count == Steps.Count &&
        Steps.All(step => step != null && !string.IsNullOrWhiteSpace(step.Id) && !string.IsNullOrWhiteSpace(step.Text)) &&
        Steps.Select(step => step.Id).Distinct(StringComparer.Ordinal).Count() == Steps.Count &&
        Steps.Select(step => step.Id).ToHashSet(StringComparer.Ordinal).SetEquals(SolutionOrder);

    internal bool Matches(Dictionary<int, string> positions, bool requireCorrectOrder)
    {
        if (positions.Count != Steps.Count) return false;
        var ordered = Enumerable.Range(0, Steps.Count).Select(position => positions.GetValueOrDefault(position, ""));
        return requireCorrectOrder
            ? SolutionOrder.SequenceEqual(ordered, StringComparer.Ordinal)
            : SolutionOrder.ToHashSet(StringComparer.Ordinal).SetEquals(ordered);
    }

    internal string TextFor(string? id) => Steps.Find(step => step.Id == id)?.Text ?? "Unanswered";
}

internal sealed class SequenceStep
{
    public string Id { get; set; } = "";
    public string Text { get; set; } = "";
}

internal sealed class Response
{
    public HashSet<int> Choices { get; set; } = new();
    public Dictionary<string, int> Cells { get; set; } = new();
    public Dictionary<int, string> SequencePositions { get; set; } = new();
    public ReviewExamResponse ReviewAnswer { get; set; } = new();
    public Dictionary<string, string[]> ReviewOptionOrders { get; set; } = new();
    public bool Flagged { get; set; }
    public bool AnswerRevealed { get; set; }
}

internal sealed class Attempt
{
    public string Path { get; set; } = "";
    public string Fingerprint { get; set; } = "";
    public string ExamTitle { get; set; } = "";
    public string ExamNumber { get; set; } = "";
    public string ExamTemplate { get; set; } = "automatic";
    public string Scope { get; set; } = "";
    public string Candidate { get; set; } = "";
    public bool Coached { get; set; }
    public DateTimeOffset Started { get; set; }
    public DateTimeOffset? Deadline { get; set; }
    public DateTimeOffset? Finished { get; set; }
    public int Current { get; set; }
    public int Threshold { get; set; }
    public int Score { get; set; }
    public int[] Items { get; set; } = [];
    public int[][] ChoiceOrder { get; set; } = [];
    public Response[] Responses { get; set; } = [];
    public SkillArea[] SkillAreas { get; set; } = [];
    public string[]? ObjectivesToReview { get; set; }
    public SkillArea[]? QuestionTypeScores { get; set; }
    public int[] Points { get; set; } = [];
    public int[] Earned { get; set; } = [];
    public bool[] Complete { get; set; } = [];
    internal string Result => Score >= Threshold ? "Pass" : "Fail";
    public override string ToString() => Finished is { } end
        ? $"{end.LocalDateTime:g}    {ExamTitle} · {Scope}    {Score}/1000    {Result}"
        : $"{ExamTitle} · {Scope}    {Candidate}";

    internal void Grade(Exam exam, DateTimeOffset now)
    {
        var questions = Items.Select(index => exam.Questions[index]).ToArray();
        Points = questions.Select(q => q.Points).ToArray();
        Earned = questions.Select((q, i) => q.Earned(Responses[i])).ToArray();
        Complete = questions.Select((q, i) => q.Complete(Responses[i])).ToArray();
        SkillAreas = exam.Objectives.GroupBy(objective => objective.Section, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var ids = group.Select(objective => objective.Id).ToHashSet();
                var matches = Enumerable.Range(0, questions.Length)
                    .Where(i => questions[i].ObjectiveIds.Any(ids.Contains)).ToArray();
                return new SkillArea(group.Key, matches.Sum(i => Earned[i]), matches.Sum(i => Points[i]));
            }).Where(area => area.Available > 0).ToArray();
        ExamNumber = exam.Number;
        var missedObjectives = questions.Where((_, i) => Earned[i] < Points[i])
            .SelectMany(q => q.ObjectiveIds).ToHashSet(StringComparer.OrdinalIgnoreCase);
        ObjectivesToReview = exam.Objectives.Where(o => !o.IsParent && missedObjectives.Contains(o.Id))
            .OrderBy(o => o.SortKey).Select(o => o.Label).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var pbqSets = exam.PracticeSets.Where(s => s.Title.Contains("PBQ Practice", StringComparison.OrdinalIgnoreCase))
            .Select(s => s.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        QuestionTypeScores = Enumerable.Range(0, questions.Length)
            .GroupBy(i => questions[i].IsPbq || (questions[i].PracticeSetId is { } id && pbqSets.Contains(id)))
            .OrderBy(group => group.Key)
            .Select(group => new SkillArea(group.Key ? "Graded PBQ score" : "Graded choice-question score",
                group.Sum(i => Earned[i]), group.Sum(i => Points[i]))).ToArray();
        Score = (int)Math.Floor(1000m * Earned.Sum() / Points.Sum());
        Finished = Deadline is { } deadline && deadline < now ? deadline : now;
    }
}

internal sealed class StudentState
{
    private static readonly string Location = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CertExamStudio", "Student", "state.json");

    public List<string> Library { get; set; } = new();
    public List<Attempt> Attempts { get; set; } = new();

    public List<string> Profiles { get; set; } = new();
    public string ActiveProfile { get; set; } = "";

    internal static StudentState Load() => File.Exists(Location)
        ? FromJson(File.ReadAllText(Location)) : new();

    internal static StudentState FromJson(string json)
    {
        var state = JsonSerializer.Deserialize<StudentState>(json) ?? new();
        state.Profiles ??= new();
        foreach (var attempt in state.Attempts.OrderBy(attempt => attempt.Started))
        {
            string candidate = attempt.Candidate.Trim();
            if (candidate.Length > 0 && !state.Profiles.Contains(candidate, StringComparer.OrdinalIgnoreCase))
                state.Profiles.Add(candidate);
        }
        if (string.IsNullOrWhiteSpace(state.ActiveProfile))
            state.ActiveProfile = state.Attempts.OrderByDescending(attempt => attempt.Started)
                .Select(attempt => attempt.Candidate.Trim()).FirstOrDefault(candidate => candidate.Length > 0) ?? "";
        return state;
    }

    internal void SelectProfile(string name)
    {
        name = name.Trim();
        if (name.Length == 0) throw new InvalidDataException("Enter a candidate name.");
        var saved = Profiles.Find(profile => string.Equals(profile, name, StringComparison.OrdinalIgnoreCase));
        if (saved == null) Profiles.Add(saved = name);
        ActiveProfile = saved;
    }

    internal void Save()
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Location)!);
        string temp = Location + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(this));
            File.Move(temp, Location, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}




