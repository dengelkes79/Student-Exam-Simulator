using System;
using System.Collections.Generic;
using System.Linq;
namespace Student_Exam_Simulator;

public sealed class ReviewChoice
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Text { get; set; } = "";
    public string Concept { get; set; } = "";
}

public sealed class ReviewCriterion
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Prompt { get; set; } = "";
    public int Points { get; set; } = 1;
    public string AcceptedConcept { get; set; } = "";
    public List<ReviewChoice> Choices { get; set; } = new();
}

public sealed class ReviewExamResponse
{
    public Dictionary<string, string> Choices { get; set; } = new();
    public List<string> RankedFindings { get; set; } = new();
    public LogAnalysisAnswer? IncidentFindings { get; set; }
}

public sealed record ReviewExamScore(int EarnedPoints, int AvailablePoints);

public sealed record ReviewExamAttempt(ReviewExamResponse Response, ReviewExamScore Score);

public sealed class ReviewExamRubric
{
    public List<ReviewCriterion> Criteria { get; set; } = new();

    internal bool IsValid => Criteria.Count > 0 &&
        Criteria.Select(c => c.Id).Distinct().Count() == Criteria.Count &&
        Criteria.All(c => c.Points is >= 1 and <= 100 &&
            !string.IsNullOrWhiteSpace(c.Prompt) && !string.IsNullOrWhiteSpace(c.AcceptedConcept) &&
            c.Choices.Count >= 2 && c.Choices.Select(o => o.Id).Distinct().Count() == c.Choices.Count &&
            c.Choices.All(o => !string.IsNullOrWhiteSpace(o.Text) && !string.IsNullOrWhiteSpace(o.Concept)) &&
            c.Choices.Any(o => o.Concept.Equals(c.AcceptedConcept, StringComparison.OrdinalIgnoreCase)) &&
            c.Choices.Any(o => !o.Concept.Equals(c.AcceptedConcept, StringComparison.OrdinalIgnoreCase)));

    internal bool CanGrade(LogAnalysisData data)
    {
        if (!IsValid) return false;
        if (!data.UsesQuestionScenario)
        {
            var ids = data.Events.Select(row => row.Id).ToHashSet();
            return data.RcaRubric != null &&
                new[] { data.AccountPoints, data.TimelinePoints, data.EvidencePoints, data.ResponsePoints }
                    .All(points => points is >= 1 and <= 100) &&
                !string.IsNullOrWhiteSpace(data.Key.Account) &&
                data.Events.Any(row => row.Account.Trim().Equals(data.Key.Account, StringComparison.OrdinalIgnoreCase)) &&
                data.Key.Timeline.Count > 0 && data.Key.Timeline.All(ids.Contains) &&
                data.Key.Evidence.Count > 0 && data.Key.Evidence.All(ids.Contains) &&
                !string.IsNullOrWhiteSpace(data.Key.Response) && data.Responses.Contains(data.Key.Response);
        }
        if (!data.IsVulnerabilityReview) return true;
        var findings = data.Events.Where(LogAnalysisData.IsScanFinding).Select(row => row.Id).ToHashSet();
        return data.TimelinePoints is >= 1 and <= 100 && findings.Count >= 2 &&
            data.Key.Timeline.Count == findings.Count && findings.SetEquals(data.Key.Timeline);
    }

    public ReviewExamScore Grade(LogAnalysisData data, ReviewExamResponse response)
    {
        if (!CanGrade(data))
            throw new InvalidOperationException("Configure a valid auto-scoring rubric before grading.");
        int available = Criteria.Sum(criterion => criterion.Points);
        int earned = 0;
        foreach (var criterion in Criteria)
        {
            if (response.Choices.TryGetValue(criterion.Id, out var selected) &&
                criterion.Choices.FirstOrDefault(choice => choice.Id == selected) is { } option &&
                option.Concept.Equals(criterion.AcceptedConcept, StringComparison.OrdinalIgnoreCase))
                earned += criterion.Points;
        }
        if (data.IsVulnerabilityReview)
        {
            available += data.TimelinePoints;
            if (data.Key.Timeline.SequenceEqual(response.RankedFindings)) earned += data.TimelinePoints;
        }
        if (!data.UsesQuestionScenario)
        {
            available += data.TotalPoints;
            if (response.IncidentFindings is { } incident) earned += data.Grade(incident);
        }
        return new(earned, available);
    }
}
