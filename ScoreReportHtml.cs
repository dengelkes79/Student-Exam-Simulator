using System;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Student_Exam_Simulator;

internal static class ScoreReportHtml
{
    internal static string Render(Attempt attempt)
    {
        string exam = $"{attempt.ExamNumber} {attempt.ExamTitle}";
        bool comptia = exam.Contains("CompTIA", StringComparison.OrdinalIgnoreCase) ||
            Regex.IsMatch(exam, @"\b(?:CS0|SY0|220|N10|PT0|CAS|XK0|PK0|CV0|DA0|SK0)-\d+\b", RegexOptions.IgnoreCase);
        bool microsoft = !comptia && (exam.Contains("Microsoft", StringComparison.OrdinalIgnoreCase) ||
            Regex.IsMatch(exam, @"\b(?:AI|AZ|DP|SC|PL|MS|MD|MB|AB)-\d+\b", RegexOptions.IgnoreCase));
        switch (attempt.ExamTemplate)
        {
            case "general":
                comptia = microsoft = false;
                break;
            case "comptia":
                comptia = true;
                microsoft = false;
                break;
            case "microsoft":
                comptia = false;
                microsoft = true;
                break;
        }
        if (comptia) return RenderCompTia(attempt);
        string name = microsoft ? "Microsoft practice" : "Certification practice";
        string variant = microsoft ? "microsoft" : "general";
        string elapsed = attempt.Finished is { } end ? (end - attempt.Started).ToString(@"d\.hh\:mm\:ss") : "—";
        if (elapsed.StartsWith("0.", StringComparison.Ordinal)) elapsed = elapsed[2..];

        var report = new StringBuilder("""
            <!doctype html><html lang="en"><head><meta charset="utf-8">
            <meta name="viewport" content="width=device-width,initial-scale=1">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'">
            <title>Practice Score Report</title><style>
            *{box-sizing:border-box}
            html{font:16px "Segoe UI","Liberation Sans",sans-serif;color:#17223c;background:#f5f6fa}
            body{margin:0} header{padding:18px 28px;background:#2f266e;color:#fff} header strong{font-size:21px}
            main{max-width:1060px;margin:0 auto;padding:25px 24px 36px}
            h1{font-size:32px;margin:5px 0 8px}h2{font-size:20px;margin:0 0 14px}p{line-height:1.5}
            .subtitle,.note{color:#505c73}.note{font-size:14px}.eyebrow{font-size:14px;font-weight:700;margin:0}
            .card{background:#fff;border:1px solid #dee2eb;border-radius:12px;padding:20px;margin:16px 0}
            .stats{display:grid;grid-template-columns:repeat(auto-fit,minmax(150px,1fr));gap:12px}
            .stat{background:#eff0fa;padding:12px 14px;border-radius:8px}.stat b{display:block;font-size:22px;margin-top:5px}
            .pass{color:#17623a}.fail{color:#9b292a}.meta{display:flex;flex-wrap:wrap;gap:12px 28px;margin-top:16px}
            .skill{margin:14px 0}.skill b{display:block;margin-bottom:5px}
            progress{display:block;width:100%;height:15px;accent-color:#285d9e}
            .microsoft header{background:#244466}.microsoft .stat{background:#eaf2fa}
            li{margin:8px 0}details summary{cursor:pointer;font-weight:600}
            </style></head>
            """);
        report.Append($"<body class='{variant}'><header><strong>CertExam Studio</strong> &nbsp;·&nbsp; Student Edition</header><main>")
            .Append($"<p class='eyebrow'>{name}</p><h1>Practice Score Report</h1><p class='subtitle'>{H(attempt.ExamTitle)} &nbsp;·&nbsp; {H(attempt.Scope)}</p>")
            .Append("<section class='card' aria-label='Result'><div class='stats'>")
            .Append($"<div class='stat'>Result<b class='{(attempt.Result == "Pass" ? "pass" : "fail")}'>{H(attempt.Result)}</b></div>")
            .Append($"<div class='stat'>Practice score<b>{attempt.Score:N0} / 1,000</b></div>")
            .Append($"<div class='stat'>Passing target<b>{attempt.Threshold:N0} / 1,000</b></div>")
            .Append($"<div class='stat'>Points earned<b>{attempt.Earned.Sum():N0} / {attempt.Points.Sum():N0}</b></div></div>")
            .Append($"<div class='meta'><span>Candidate <b>{H(attempt.Candidate)}</b></span><span>Completed <b>{H(attempt.Finished?.LocalDateTime.ToString("g") ?? "—")}</b></span><span>Elapsed <b>{H(elapsed)}</b></span></div></section>");


        report.Append($"<section class='card'><h2>Performance by skill area</h2>");
        if (attempt.SkillAreas.Length == 0)
            report.Append("<p>Skill-area results are unavailable for this attempt.</p>");
        foreach (var area in attempt.SkillAreas)
        {
            int percent = area.Available > 0 ? Math.Clamp((int)Math.Round(100.0 * area.Earned / area.Available), 0, 100) : 0;
            report.Append($"<div class='skill'><b>{H(area.Name)}</b><progress max='100' value='{percent}' aria-label='{H(area.Name)}' aria-valuetext='{percent}%'></progress>");
            if (!microsoft) report.Append($"<span class='note'>{area.Earned:N0} / {area.Available:N0} practice points</span>");
            report.Append("</div>");
        }
        report.Append("</section>");
        return report.Append("<p class='note'>Practice scoring uses the questions and weights in this attempt. Certification vendors use their own scoring models.</p></main></body></html>").ToString();
    }

    private static string RenderCompTia(Attempt attempt)
    {
        var report = new StringBuilder("""
            <!doctype html><html lang="en"><head><meta charset="utf-8">
            <meta name="viewport" content="width=device-width,initial-scale=1">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'">
            <title>Practice Score Report</title><style>
            *{box-sizing:border-box}html{font:16px "Segoe UI","Liberation Sans",sans-serif;background:#f0f1f3;color:#202124}
            body{margin:0;padding:16px}main{max-width:1020px;margin:auto;padding:clamp(18px,4vw,46px);background:white;border:1px solid #c9cbd0}
            h1{text-align:center;font-size:clamp(22px,3vw,30px);margin:0 0 12px}
            .scope{text-align:center;color:#505761;margin-bottom:24px}dl{margin:0 0 22px}
            dl div{margin:4px 0}dt,dd{display:inline;margin:0}dt{font-weight:700;text-transform:uppercase}
            h2{font-size:18px;margin-top:24px}li{margin:4px 0}summary{cursor:pointer;font-weight:600}
            .note{border-top:1px solid #d7d9dd;padding-top:14px;margin-top:24px;color:#505761;font-size:14px;line-height:1.5}
            </style></head><body><main>
            """);
        string number = string.IsNullOrWhiteSpace(attempt.ExamNumber) ? "" : $" · {H(attempt.ExamNumber)}";
        report.Append($"<h1>{H(attempt.ExamTitle)} Practice Score Report{number}</h1><p class='scope'>{H(attempt.Scope)}</p><dl>");
        void Field(string label, string value) =>
            report.Append($"<div><dt>{H(label)}</dt> <dd>{H(value)}</dd></div>");

        Field("Candidate", attempt.Candidate);
        Field("Completed", attempt.Finished?.LocalDateTime.ToString("g") ?? "—");
        Field("Passing score", $"{attempt.Threshold / 10m:0.#}%");
        Field("Candidate score", $"{attempt.Score / 10m:0.#}%");
        Field("Pass / Fail", attempt.Result);
        Field("Graded score", $"{attempt.Earned.Sum()} / {attempt.Points.Sum()} points");
        if (attempt.QuestionTypeScores is { } scores)
            foreach (var score in scores) Field(score.Name, $"{score.Earned} / {score.Available} points");
        report.Append("</dl><h2>Objectives to review</h2>");
        if (attempt.ObjectivesToReview is not { } objectives)
            report.Append("<p>Objective-level results are unavailable for this attempt.</p>");
        else if (objectives.Length == 0)
            report.Append("<p>No missed or partially answered items were linked to a sub-objective.</p>");
        else
        {
            report.Append("<p>Missed or partially answered items were linked to these objectives.</p><ul>");
            foreach (string objective in objectives) report.Append($"<li>{H(objective)}</li>");
            report.Append("</ul>");
        }
        var missed = Enumerable.Range(0, Math.Min(attempt.Points.Length, attempt.Earned.Length))
            .Where(i => attempt.Earned[i] < attempt.Points[i]).ToArray();
        if (missed.Length > 0)
        {
            report.Append("<details><summary>Missed or partial items</summary><ul>");
            foreach (int i in missed)
                report.Append($"<li>Question {i + 1} · {attempt.Earned[i]} / {attempt.Points[i]} points</li>");
            report.Append("</ul></details>");
        }
        return report.Append("<p class='note'><strong>Practice report only.</strong> Percentages represent simulator scores. " +
            "CompTIA uses its own scaled scoring. Choice questions require the exact set of correct selections. " +
            "Matrix questions award credit for each correctly completed cell. Review PBQs award points according to their automatic grading criteria.</p></main></body></html>").ToString();
    }
    private static string H(string value) => WebUtility.HtmlEncode(value);
}

