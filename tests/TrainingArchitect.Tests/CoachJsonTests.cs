using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using TrainingArchitect.Client.Models;
using TrainingArchitect.Client.Pages;
using TrainingArchitect.Client.Services;
using TrainingArchitect.Core.Models;
using TrainingArchitect.Core.Services;
using TrainingArchitect.Services;

namespace TrainingArchitect.Tests;

public sealed class CoachJsonTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
    private const string Data = """{"note":"Z3+4 36.6% >= 20% für <script> &"}""";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RenderJsonWithLineNumbers_EncodesAthleteText(bool includeLineNumbers)
    {
        var markup = (string)typeof(Coach).GetMethod("RenderJsonWithLineNumbers", PrivateStatic)!
            .Invoke(null, [Data, includeLineNumbers])!;

        Assert.DoesNotContain("<script>", markup);
        Assert.Contains("&lt;script&gt;", markup);
        Assert.Contains("&amp;", markup);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RenderFormattedJson_EncodesAthleteText(bool includeLineNumbers)
    {
        var markup = (MarkupString)typeof(Coach).GetMethod("RenderFormattedJson", PrivateStatic)!
            .Invoke(null, [Data, includeLineNumbers])!;

        Assert.DoesNotContain("<script>", markup.Value);
        Assert.Contains("&lt;script&gt;", markup.Value);
        Assert.Contains("&amp;", markup.Value);
    }

    [Fact]
    public void RenderFormattedJson_InvalidJsonStillEncodesAthleteText()
    {
        var markup = (MarkupString)typeof(Coach).GetMethod("RenderFormattedJson", PrivateStatic)!
            .Invoke(null, ["<script>", true])!;

        Assert.DoesNotContain("<script>", markup.Value);
        Assert.Contains("&lt;script&gt;", markup.Value);
    }

    [Fact]
    public async Task CopyJson_UsesReadableJsonAndPreservesData()
    {
        var session = new AthleteSession(
            new DataClient(Data), new ServerCredentialStore(), NullLogger<AthleteSession>.Instance);
        await session.ConnectAsync("__ATHLETE_ID__", "__API_KEY__", CoachLanguage.English, AthleteProfileGoal.Fitness, false);
        var js = new RecordingJsRuntime();
        var coach = new Coach();
        typeof(Coach).GetProperty("Session", PrivateInstance)!.SetValue(coach, session);
        typeof(Coach).GetProperty("JS", PrivateInstance)!.SetValue(coach, js);

        await (Task)typeof(Coach).GetMethod("CopyJsonAsync", PrivateInstance)!.Invoke(coach, null)!;

        Assert.Equal("trainingArchitect.copyText", js.Identifier);
        var copied = Assert.IsType<string>(Assert.Single(js.Arguments!));
        Assert.Contains("Z3+4 36.6% >= 20% für <script> &", copied);
        Assert.DoesNotContain("\\u", copied, StringComparison.OrdinalIgnoreCase);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Data), JsonNode.Parse(copied)));
    }

    [Fact]
    public async Task ViewsAndPlanRequestCopy_FormatEscapedJsonWithoutChangingData()
    {
        const string escaped = """{"note":"Z3\u002B4 36.6% \u003E= 20% f\u00FCr \u003Ctag\u003E \u0026"}""";
        var session = new AthleteSession(
            new DataClient(escaped), new ServerCredentialStore(), NullLogger<AthleteSession>.Instance);
        await session.ConnectAsync("__ATHLETE_ID__", "__API_KEY__", CoachLanguage.English, AthleteProfileGoal.Fitness, false);
        var js = new RecordingJsRuntime();
        var coach = new Coach();
        typeof(Coach).GetProperty("Session", PrivateInstance)!.SetValue(coach, session);
        typeof(Coach).GetProperty("JS", PrivateInstance)!.SetValue(coach, js);
        typeof(Coach).GetField("_planRequestJson", PrivateInstance)!.SetValue(coach, escaped);

        await (Task)typeof(Coach).GetMethod("CopyPlanRequestJsonAsync", PrivateInstance)!.Invoke(coach, null)!;

        Assert.Equal("trainingArchitect.copyText", js.Identifier);
        var copied = Assert.IsType<string>(Assert.Single(js.Arguments!));
        var parsed = (string)typeof(Coach).GetProperty("DataParsedPrettyJson", PrivateInstance)!.GetValue(coach)!;
        var raw = (string)typeof(Coach).GetProperty("DataRawPrettyJson", PrivateInstance)!.GetValue(coach)!;
        foreach (var output in new[] { copied, parsed, raw })
        {
            Assert.Contains("Z3+4 36.6% >= 20% für <tag> &", output);
            Assert.DoesNotContain("\\u", output, StringComparison.OrdinalIgnoreCase);
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(escaped), JsonNode.Parse(output)));
        }

        var markup = (MarkupString)typeof(Coach).GetMethod("RenderFormattedJson", PrivateStatic)!
            .Invoke(null, [escaped, true])!;
        Assert.Contains("&lt;tag&gt; &amp;", markup.Value);
        Assert.Contains("Z3+4 36.6% >= 20% für <tag> &", System.Net.WebUtility.HtmlDecode(markup.Value));
    }

    [Fact]
    public void EditedPlanJson_PreservesReadableText()
    {
        const string plan = """{"note":"f\u00FCr <warmup>","workouts":[{"date":"2026-11-30","name":"Z3\u002B4"}]}""";
        using var document = JsonDocument.Parse(plan);
        var workout = PlanWorkoutViewModel.TryCreate(document.RootElement.GetProperty("workouts")[0], 0)!;
        var output = (string)typeof(Coach).GetMethod("SerializePlanUploadJson", PrivateStatic)!
            .Invoke(null, [document.RootElement, new[] { workout }])!;

        Assert.Contains("für <warmup>", output);
        Assert.Contains("Z3+4", output);
        Assert.DoesNotContain("\\u", output, StringComparison.OrdinalIgnoreCase);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(plan), JsonNode.Parse(output)));
    }

    [Fact]
    public void RewrittenDatasets_StayReadableInAssessAndPlanPrompts()
    {
        const string data = """{"week_starting":"2026-11-30","note":"Z3\u002B4 36.6% \u003E= 20% f\u00FCr"}""";
        var overrides = new[] { new WeekTargetOverride(new DateOnly(2026, 11, 30), TrainingPhase.Base, false, 8, 320) };
        var withTargets = TrainingPlanOverrideApplier.Apply(data, overrides);
        var withoutWorkouts = PlannedWorkoutOverrideApplier.Clear(withTargets);

        foreach (var rewritten in new[] { withTargets, withoutWorkouts })
        {
            Assert.Contains("Z3+4 36.6% >= 20% für", rewritten);
            Assert.DoesNotContain("\\u", rewritten, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(JsonNode.Parse(data)!["note"]!.GetValue<string>(), JsonNode.Parse(rewritten)!["note"]!.GetValue<string>());
        }

        var assessment = PromptBuilder.BuildAssessPrompt(new AssessRequest(withTargets, "fitness", "de", AssessmentType.Week));
        var plan = PromptBuilder.BuildPlanPrompt(new PlanRequest(withoutWorkouts, "fitness", "de",
            PlanningScope.CurrentWeek, new PlanConstraints(null, [])));
        Assert.Contains(withTargets, assessment);
        Assert.Contains(withoutWorkouts, plan);
    }

    [Theory]
    [InlineData("""{"note":"Z3\u002B4 f\u00FCr"}""")]
    [InlineData("""{"workouts":[{"activity_type":"Ride","description":"Z3\u002B4 f\u00FCr","steps":[{"duration_seconds":3600,"power_pct_ftp":50}]}]}""")]
    public void NormalizePlan_PreservesReadableText(string plan)
    {
        var normalized = PlanUploadNormalizer.Normalize(plan);

        Assert.Contains("Z3+4 für", normalized);
        Assert.DoesNotContain("\\u", normalized, StringComparison.OrdinalIgnoreCase);
        var original = JsonNode.Parse(plan)!;
        var result = JsonNode.Parse(normalized)!;
        var originalText = original["note"] ?? original["workouts"]![0]!["description"];
        var resultText = result["note"] ?? result["workouts"]![0]!["description"];
        Assert.Equal(originalText!.GetValue<string>(), resultText!.GetValue<string>());
    }

    private sealed class DataClient(string json) : IAthleteDataClient
    {
        public Task<AthleteDataResult> FetchAsync(string athleteId, string apiKey, CancellationToken ct = default) =>
            Task.FromResult(new AthleteDataResult { DataParsed = JsonSerializer.Deserialize<JsonElement>(json), DataRaw = json });
    }

    private sealed class RecordingJsRuntime : IJSRuntime
    {
        public string? Identifier { get; private set; }
        public object?[]? Arguments { get; private set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            Identifier = identifier;
            Arguments = args;
            return ValueTask.FromResult(default(TValue)!);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            InvokeAsync<TValue>(identifier, args);
    }
}
