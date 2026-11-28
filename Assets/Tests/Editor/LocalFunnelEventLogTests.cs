using System;
using System.IO;
using NUnit.Framework;
using MyriadOfDragons.Metagame;

public sealed class LocalFunnelEventLogTests
{
    private string _directory;

    [SetUp]
    public void SetUp() { _directory = Path.Combine(Path.GetTempPath(), "myriad-funnel-tests-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_directory); }
    [TearDown]
    public void TearDown() { try { Directory.Delete(_directory, true); } catch (Exception) { } }

    [Test]
    public void EventsAreBoundedAndContainNoIdentityFields()
    {
        LocalFunnelEventLog log = new LocalFunnelEventLog(Path.Combine(_directory, "events.json"));
        for (int i = 0; i < 205; i++) log.Record("step_" + i, null, DateTime.UtcNow);
        Assert.That(log.EventCountForTests, Is.EqualTo(LocalFunnelEventLog.MaxEvents));
        string json = File.ReadAllText(Path.Combine(_directory, "events.json"));
        Assert.That(json, Does.Not.Contain("playerId"));
        Assert.That(json, Does.Not.Contain("deviceId"));
    }

    [Test]
    public void CorruptStorageRecoversEmpty()
    {
        string path = Path.Combine(_directory, "events.json");
        File.WriteAllText(path, "not-json");
        LocalFunnelEventLog log = new LocalFunnelEventLog(path);
        Assert.That(log.EventCountForTests, Is.Zero);
    }

    [Test]
    public void ConsentOffDoesNotWriteAndConsentOnWritesLocally()
    {
        LocalFunnelEventLog blockedLog = new LocalFunnelEventLog(Path.Combine(_directory, "blocked.json"));
        FunnelTelemetry blocked = new FunnelTelemetry(() => null, () => false, null, null, blockedLog);
        Assert.That(blocked.Fire(FunnelSteps.AppOpen), Is.False);
        Assert.That(blockedLog.EventCountForTests, Is.Zero);

        LocalFunnelEventLog allowedLog = new LocalFunnelEventLog(Path.Combine(_directory, "allowed.json"));
        FunnelTelemetry allowed = new FunnelTelemetry(() => null, () => true, null, null, allowedLog);
        Assert.That(allowed.Fire(FunnelSteps.AppOpen), Is.True);
        Assert.That(allowedLog.EventCountForTests, Is.EqualTo(1));
    }

    [Test]
    public void DailyAggregatesRetainFourteenDaysAndTrackFirstClash()
    {
        LocalFunnelEventLog log = new LocalFunnelEventLog(Path.Combine(_directory, "events.json"));
        DateTime day = new DateTime(2026, 11, 1, 10, 0, 0, DateTimeKind.Utc);
        log.Record(FunnelSteps.AppOpen, null, day);
        log.Record(FunnelSteps.BattleStart, null, day.AddSeconds(2));
        log.Record(FunnelSteps.FirstClashResolved, null, day.AddSeconds(7));
        log.Record(FunnelSteps.MatchResult, null, day.AddSeconds(20));
        for (int i = 1; i <= 13; i++) log.Record(FunnelSteps.AppOpen, null, day.AddDays(i));
        Assert.That(log.DayCountForTests, Is.EqualTo(LocalFunnelEventLog.AggregateDays));
        Assert.That(log.Summary(), Does.Contain("first_clash_s=7"));
        Assert.That(log.Summary(), Does.Contain("battles=1/1"));
    }

    [Test]
    public void SessionEndIsRecordedAsAnEvent()
    {
        LocalFunnelEventLog log = new LocalFunnelEventLog(Path.Combine(_directory, "events.json"));
        log.Record(FunnelSteps.AppOpen, null, DateTime.UtcNow);
        log.Record(FunnelSteps.SessionEnd, null, DateTime.UtcNow.AddMinutes(9));
        Assert.That(log.Summary(), Does.Contain("session_end"));
        Assert.That(log.Summary(), Does.Contain("Last session length seconds: 540"));
    }

    [Test]
    public void TutorialSkipIsNeverCompletedAndCohortUsesTheInstallStatus()
    {
        LocalFunnelEventLog skippedLog = new LocalFunnelEventLog(Path.Combine(_directory, "skipped.json"));
        skippedLog.Record(FunnelSteps.TutorialStepReached, "Formation", DateTime.UtcNow);
        skippedLog.Record(FunnelSteps.TutorialSkipRequested, null, DateTime.UtcNow.AddSeconds(1));
        skippedLog.Record(FunnelSteps.TutorialSkipped, null, DateTime.UtcNow.AddSeconds(2));
        Assert.That(skippedLog.Summary(), Does.Contain("Tutorial: skipped,"));
        Assert.That(LocalFunnelEventLog.CohortOf(new LocalFunnelEventLog.InstallRecordForCohort { tutorialCompletionStatus = "skipped" }), Is.EqualTo("skipped"));
        Assert.That(skippedLog.Summary(), Does.Not.Contain("Tutorial: completed,"));
    }

    [Test]
    public void CancelledSkipCanStillCompleteAndAbandonedNeedsAStartedTutorial()
    {
        LocalFunnelEventLog completedLog = new LocalFunnelEventLog(Path.Combine(_directory, "completed.json"));
        completedLog.Record(FunnelSteps.TutorialStepReached, "Formation", DateTime.UtcNow);
        completedLog.Record(FunnelSteps.TutorialSkipRequested, null, DateTime.UtcNow.AddSeconds(1));
        completedLog.Record(FunnelSteps.TutorialCompleted, null, DateTime.UtcNow.AddSeconds(2));
        Assert.That(completedLog.Summary(), Does.Contain("Tutorial: completed,"));

        LocalFunnelEventLog abandonedLog = new LocalFunnelEventLog(Path.Combine(_directory, "abandoned.json"));
        abandonedLog.Record(FunnelSteps.TutorialStepReached, "Formation", DateTime.UtcNow);
        abandonedLog.Record(FunnelSteps.SessionEnd, null, DateTime.UtcNow.AddSeconds(3));
        Assert.That(abandonedLog.Summary(), Does.Contain("Tutorial: abandoned,"));
    }
}
