using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using TrainingArchitect.Client.Components;
using TrainingArchitect.Client.Pages;
using TrainingArchitect.Client.Services;
using TrainingArchitect.Core.Models;
using TrainingArchitect.Services;

namespace TrainingArchitect.Tests;

public sealed class TrainingLoadWeekSnapshotTests
{
    [Fact]
    public async Task CurrentWeek_UsesRideLoadAgainstRideTarget()
    {
        var week = await BuildCurrentWeekAsync(
            "\"ride_load\":170,\"run_load\":44,\"total_training_load\":214,\"weekly_load_target\":240");

        Assert.Equal(170, week.ActualLoad);
        Assert.Equal(240, week.TargetLoad);
        Assert.Equal(70.8, week.AchievementPercent!.Value, 1);
        Assert.Equal(170, week.RideLoad);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\"ride_load\":null,")]
    public async Task CurrentWeek_WithoutRideLoad_FallsBackToTotalTrainingLoad(string rideLoadField)
    {
        var week = await BuildCurrentWeekAsync(
            $"{rideLoadField}\"total_training_load\":214,\"weekly_load_target\":240");

        Assert.Equal(214, week.ActualLoad);
        Assert.Equal(89.2, week.AchievementPercent!.Value, 1);
        Assert.Null(week.RideLoad);
    }

    private static async Task<MetricsSnapshot.TrainingLoadWeekSnapshot> BuildCurrentWeekAsync(string weekSummaryFields)
    {
        var json = $$"""
            {"week_starting":"2026-11-23",
             "training_load_history":[
               {"week_starting":"2026-11-16","total_training_load":200,"weekly_load_target":250,"achievement_pct":80}],
             "week_summary":{{{weekSummaryFields}}}
            }
            """;
        var session = new AthleteSession(
            new WeekDataClient(json), new ServerCredentialStore(), NullLogger<AthleteSession>.Instance);
        await session.ConnectAsync("__ATHLETE_ID__", "__API_KEY__", CoachLanguage.English, AthleteProfileGoal.Fitness, false);
        var coach = new Coach();
        typeof(Coach).GetProperty("Session", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(coach, session);

        var weeks = Assert.IsAssignableFrom<IReadOnlyList<MetricsSnapshot.TrainingLoadWeekSnapshot>>(
            typeof(Coach).GetMethod("BuildTrainingLoadHistory", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(coach, null));

        Assert.Equal(2, weeks.Count);
        Assert.Equal(200, weeks[0].ActualLoad);
        Assert.Equal(80, weeks[0].AchievementPercent);
        return Assert.Single(weeks, week => week.IsCurrentWeek);
    }

    private sealed class WeekDataClient(string json) : IAthleteDataClient
    {
        public Task<AthleteDataResult> FetchAsync(string athleteId, string apiKey, CancellationToken ct = default) =>
            Task.FromResult(new AthleteDataResult { DataParsed = JsonSerializer.Deserialize<JsonElement>(json), DataRaw = json });
    }
}
