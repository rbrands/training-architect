using System.Collections;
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

    [Fact]
    public async Task HistoryAndCurrentWeek_UseRideLoadAgainstRideTarget()
    {
        var weeks = await BuildWeeksAsync(
            "\"ride_load\":329,\"run_load\":57,\"total_training_load\":386,\"weekly_load_target\":327,\"achievement_pct\":99",
            "\"ride_load\":220,\"run_load\":44,\"total_training_load\":264,\"weekly_load_target\":240");

        Assert.Equal(2, weeks.Count);
        Assert.False(weeks[0].IsCurrentWeek);
        Assert.Equal(329, weeks[0].ActualLoad);
        Assert.Equal(327, weeks[0].TargetLoad);
        Assert.Equal(99, weeks[0].AchievementPercent);
        Assert.True(weeks[1].IsCurrentWeek);
        Assert.Equal(220, weeks[1].ActualLoad);
        Assert.Equal(240, weeks[1].TargetLoad);
        Assert.Equal(91.7, weeks[1].AchievementPercent!.Value, 1);
    }

    [Theory]
    [InlineData("", 386)]
    [InlineData("\"ride_load\":null,", 386)]
    [InlineData("\"ride_load\":0,", 0)]
    public async Task History_UsesRideLoadOrFallsBackToTotal(string rideLoadField, double expectedLoad)
    {
        var weeks = await BuildWeeksAsync(
            $"{rideLoadField}\"total_training_load\":386,\"weekly_load_target\":327,\"achievement_pct\":42",
            "\"total_training_load\":214");

        Assert.Equal(expectedLoad, weeks[0].ActualLoad);
        Assert.Equal(42, weeks[0].AchievementPercent);
    }

    [Fact]
    public async Task History_WithRideLoadAndNoTotal_IsIncluded()
    {
        var weeks = await BuildWeeksAsync("\"ride_load\":329", "\"total_training_load\":214");

        Assert.Equal(2, weeks.Count);
        Assert.Equal(329, weeks[0].ActualLoad);
    }

    [Theory]
    [InlineData("\"ride_load\":329,", 329)]
    [InlineData("", 386)]
    [InlineData("\"ride_load\":0,", 0)]
    public async Task Overview_UsesRideLoadOrFallsBackToTotal(string rideLoadField, double expectedLoad)
    {
        var json = $$"""
            {"training_load_history":[
              {"week_starting":"2026-11-16",{{rideLoadField}}"run_load":57,"total_training_load":386,
               "weekly_load_target":327,"achievement_pct":100.6,"ctl":50}]}
            """;
        var coach = await CreateCoachAsync(json);
        var weeks = Assert.IsAssignableFrom<IEnumerable>(
            typeof(Coach).GetMethod("BuildTrainingLoadHistoryTrend", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(coach, null));
        var week = Assert.Single(weeks.Cast<object>());

        Assert.Equal(expectedLoad, (double?)week.GetType().GetProperty("RideLoad")!.GetValue(week));
        Assert.Equal(327, (double?)week.GetType().GetProperty("WeeklyLoadTarget")!.GetValue(week));
        Assert.Equal(100.6, (double?)week.GetType().GetProperty("AchievementPct")!.GetValue(week));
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
        var weeks = await BuildWeeksAsync(
            "\"total_training_load\":200,\"weekly_load_target\":250,\"achievement_pct\":80",
            weekSummaryFields);

        Assert.Equal(2, weeks.Count);
        Assert.Equal(200, weeks[0].ActualLoad);
        Assert.Equal(80, weeks[0].AchievementPercent);
        return Assert.Single(weeks, week => week.IsCurrentWeek);
    }

    private static async Task<IReadOnlyList<MetricsSnapshot.TrainingLoadWeekSnapshot>> BuildWeeksAsync(
        string historyFields, string weekSummaryFields)
    {
        var json = $$"""
            {"week_starting":"2026-11-23",
             "training_load_history":[
               {"week_starting":"2026-11-16",{{historyFields}}}],
             "week_summary":{{{weekSummaryFields}}}
            }
            """;
        var coach = await CreateCoachAsync(json);

        return Assert.IsAssignableFrom<IReadOnlyList<MetricsSnapshot.TrainingLoadWeekSnapshot>>(
            typeof(Coach).GetMethod("BuildTrainingLoadHistory", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(coach, null));
    }

    private static async Task<Coach> CreateCoachAsync(string json)
    {
        var session = new AthleteSession(
            new WeekDataClient(json), new ServerCredentialStore(), NullLogger<AthleteSession>.Instance);
        await session.ConnectAsync("__ATHLETE_ID__", "__API_KEY__", CoachLanguage.English, AthleteProfileGoal.Fitness, false);
        var coach = new Coach();
        typeof(Coach).GetProperty("Session", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(coach, session);
        return coach;
    }

    private sealed class WeekDataClient(string json) : IAthleteDataClient
    {
        public Task<AthleteDataResult> FetchAsync(string athleteId, string apiKey, CancellationToken ct = default) =>
            Task.FromResult(new AthleteDataResult { DataParsed = JsonSerializer.Deserialize<JsonElement>(json), DataRaw = json });
    }
}
