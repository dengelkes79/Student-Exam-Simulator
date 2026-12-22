using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Student_Exam_Simulator;

public sealed class LogAnalysisEvent
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Time { get; set; } = "";
    public string Source { get; set; } = "";
    public string Account { get; set; } = "";
    public string Message { get; set; } = "";
    public string Raw { get; set; } = "";

    [JsonIgnore]
    public string Caption => $"{Time} · {Source} · {Message}";
}

public sealed class LogAnalysisData
{
    public string Ticket { get; set; } = "";
    public List<LogAnalysisEvent> Events { get; set; } = new();
    public List<string> Responses { get; set; } = new();
    public LogAnalysisAnswer Key { get; set; } = new();
    public LogAnalysisRca? RcaRubric { get; set; }
    public bool IsVulnerabilityReview { get; set; }
    public bool IsCommunicationReview { get; set; }
    public ReviewExamRubric? ExamRubric { get; set; }
    internal bool UsesQuestionScenario => IsVulnerabilityReview || IsCommunicationReview;
    internal string ScenarioFor(string question) => string.IsNullOrWhiteSpace(question) ? Ticket : question;
    internal int WrittenMaximum => LogAnalysisRca.PointsPerField * LogAnalysisRca.FieldCount(IsCommunicationReview);
    internal const string ScanReport = "Scan report";
    internal const string AssetInventory = "Asset inventory";
    internal string Title => IsCommunicationReview ? "Reporting and Communication Review PBQ" :
        IsVulnerabilityReview ? "Vulnerability Management Review PBQ" : "Log Analysis PBQ";

    internal static bool IsScanFinding(LogAnalysisEvent row) =>
        row.Source.Trim().Equals(ScanReport, StringComparison.OrdinalIgnoreCase);
    public int AccountPoints { get; set; } = 2;
    public int TimelinePoints { get; set; } = 3;
    public int EvidencePoints { get; set; } = 3;
    public int ResponsePoints { get; set; } = 2;

    internal int TotalPoints => IsCommunicationReview ? 0 : IsVulnerabilityReview ? TimelinePoints : AccountPoints + TimelinePoints + EvidencePoints + ResponsePoints;

    // Student Edition scores written-review decisions only when the author has supplied a valid structured rubric.
    internal bool StudentSupported
    {
        get
        {
            if (Events == null || Responses == null || Key == null || Events.Count == 0 ||
                Events.Any(row => row == null || string.IsNullOrWhiteSpace(row.Id) || string.IsNullOrWhiteSpace(row.Message)) ||
                Events.Select(row => row.Id).Distinct().Count() != Events.Count ||
                (IsVulnerabilityReview && IsCommunicationReview)) return false;
            if (!UsesQuestionScenario)
            {
                var ids = Events.Select(row => row.Id).ToHashSet();
                bool validFindings = !string.IsNullOrWhiteSpace(Key.Account) &&
                    Events.Any(row => row.Account.Trim().Equals(Key.Account, StringComparison.OrdinalIgnoreCase)) &&
                    Key.Timeline.Count > 0 && Key.Timeline.Distinct().Count() == Key.Timeline.Count && Key.Timeline.All(ids.Contains) &&
                    Key.Evidence.Count > 0 && Key.Evidence.All(ids.Contains) &&
                    Responses.Count >= 2 && !string.IsNullOrWhiteSpace(Key.Response) && Responses.Contains(Key.Response) &&
                    new[] { AccountPoints, TimelinePoints, EvidencePoints, ResponsePoints }.All(points => points is >= 1 and <= 100);
                if (!validFindings) return false;
            }
            return ExamRubric != null ? ExamRubric.CanGrade(this) : !UsesQuestionScenario && RcaRubric == null;
        }
    }

    internal int StudentPoints => ExamRubric?.Grade(this, new ReviewExamResponse()).AvailablePoints ?? TotalPoints;

    internal int StudentEarned(ReviewExamResponse answer) => ExamRubric != null
        ? ExamRubric.Grade(this, answer).EarnedPoints
        : answer.IncidentFindings is { } findings ? Grade(findings) : 0;

    internal bool StudentComplete(ReviewExamResponse answer)
    {
        if (ExamRubric != null && !ExamRubric.Criteria.All(criterion =>
            answer.Choices.TryGetValue(criterion.Id, out string? selected) && criterion.Choices.Any(choice => choice.Id == selected)))
            return false;
        if (IsCommunicationReview) return true;
        if (IsVulnerabilityReview)
        {
            var findings = Events.Where(IsScanFinding).Select(row => row.Id).ToHashSet();
            return answer.RankedFindings.Count == findings.Count && findings.SetEquals(answer.RankedFindings);
        }
        return answer.IncidentFindings is { } incident &&
            !string.IsNullOrWhiteSpace(incident.Account) && incident.Timeline.Count > 0 &&
            incident.Timeline.All(id => !string.IsNullOrEmpty(id)) &&
            incident.Timeline.Distinct().Count() == incident.Timeline.Count &&
            incident.Evidence.Count > 0 && !string.IsNullOrWhiteSpace(incident.Response);
    }

    internal static bool HasStudentResponse(ReviewExamResponse answer) =>
        answer.Choices.Count > 0 || answer.RankedFindings.Any(id => !string.IsNullOrEmpty(id)) ||
        (answer.IncidentFindings is { } incident && (incident.Account.Length > 0 ||
            incident.Timeline.Any(id => !string.IsNullOrEmpty(id)) || incident.Evidence.Count > 0 || incident.Response.Length > 0));

    internal int Grade(LogAnalysisAnswer answer)
    {
        if (IsCommunicationReview) return 0;
        if (IsVulnerabilityReview) return Key.Timeline.SequenceEqual(answer.Timeline) ? TimelinePoints : 0;
        int score = 0;
        if (string.Equals(Key.Account, answer.Account, StringComparison.OrdinalIgnoreCase)) score += AccountPoints;
        if (Key.Timeline.SequenceEqual(answer.Timeline)) score += TimelinePoints;
        if (Key.Evidence.ToHashSet().SetEquals(answer.Evidence)) score += EvidencePoints;
        if (Key.Response == answer.Response) score += ResponsePoints;
        return score;
    }
}

public sealed class LogAnalysisAnswer
{
    public string Account { get; set; } = "";
    public List<string> Timeline { get; set; } = new();
    public List<string> Evidence { get; set; } = new();
    public string Response { get; set; } = "";
    public LogAnalysisRca? Rca { get; set; }
}

public sealed class LogAnalysisRca
{
    public string WhatHappened { get; set; } = "";
    public string LikelyRootCause { get; set; } = "";
    public string ConfirmedImpact { get; set; } = "";
    public string NeedsVerification { get; set; } = "";

    internal const int PointsPerField = 2;
    internal static readonly IReadOnlyList<(string Label, Func<LogAnalysisRca, string> Read, Action<LogAnalysisRca, string> Write)> Fields =
    [
        ("What happened", r => r.WhatHappened, (r, text) => r.WhatHappened = text),
        ("Likely root cause", r => r.LikelyRootCause, (r, text) => r.LikelyRootCause = text),
        ("Confirmed impact", r => r.ConfirmedImpact, (r, text) => r.ConfirmedImpact = text),
        ("What still needs verification", r => r.NeedsVerification, (r, text) => r.NeedsVerification = text)
    ];
    private static readonly string[] ReviewLabels =
        ["Why this finding comes first", "Remediation plan", "How to verify remediation", "Exception or follow-up"];
    private static readonly string[] CommunicationLabels = ["Shift handoff", "Management update"];
    internal static int FieldCount(bool communicationReview) => communicationReview ? CommunicationLabels.Length : Fields.Count;
    internal static string Label(int index, bool vulnerabilityReview, bool communicationReview = false) =>
        communicationReview ? CommunicationLabels[index] : vulnerabilityReview ? ReviewLabels[index] : Fields[index].Label;
    internal static int MaximumPoints => PointsPerField * Fields.Count;
}

public sealed class LogAnalysisRcaAttempt
{
    public LogAnalysisRca Response { get; set; } = new();
    public LogAnalysisAnswer? Findings { get; set; }
    public int LogScore { get; set; }
    public int LogMaximum { get; set; }
    public List<string> RankedFindings { get; set; } = new();
    public int[]? RcaScores { get; set; }
    public string Feedback { get; set; } = "";
}
