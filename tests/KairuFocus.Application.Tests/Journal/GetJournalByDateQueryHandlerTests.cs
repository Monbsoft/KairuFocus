using KairuFocus.Application.Journal.Queries.GetJournalByDate;
using KairuFocus.Application.Tests.Common;
using KairuFocus.Application.Tests.Pomodoro;
using KairuFocus.Application.Tests.Tasks;
using KairuFocus.Domain.Identity;
using KairuFocus.Domain.Journal;
using KairuFocus.Domain.Pomodoro;
using KairuFocus.Domain.Tasks;
using Microsoft.Extensions.Logging.Abstractions;

namespace KairuFocus.Application.Tests.Journal;

public sealed class GetJournalByDateQueryHandlerTests
{
    private static readonly UserId OwnerId = FakeCurrentUserService.TestUserId;

    private readonly FakeJournalEntryRepository _journalRepo = new();
    private readonly FakePomodoroSessionRepository _sessionRepo = new();
    private readonly FakeTaskRepository _taskRepo = new();
    private readonly GetJournalByDateQueryHandler _sut;

    public GetJournalByDateQueryHandlerTests() =>
        _sut = new GetJournalByDateQueryHandler(
            _journalRepo,
            _sessionRepo,
            _taskRepo,
            new FakeCurrentUserService(),
            NullLogger<GetJournalByDateQueryHandler>.Instance);

    [Fact]
    public async Task Should_ReturnEntries_When_DateHasEntries()
    {
        var date = new DateOnly(2026, 1, 15);
        var occurredAt = date.ToDateTime(new TimeOnly(10, 0), DateTimeKind.Utc);
        _journalRepo.Entries.Add(JournalEntry.Create(JournalEventType.SprintStarted, Guid.NewGuid(), occurredAt, OwnerId));

        var result = await _sut.Handle(new GetJournalByDateQuery(date));

        Assert.Single(result.Entries);
    }

    [Fact]
    public async Task Should_ReturnEmptyList_When_DateHasNoEntries()
    {
        var date = new DateOnly(2026, 1, 15);

        var result = await _sut.Handle(new GetJournalByDateQuery(date));

        Assert.Empty(result.Entries);
    }

    [Fact]
    public async Task Should_NotReturnOtherDateEntries_When_FilteringByDate()
    {
        var targetDate = new DateOnly(2026, 1, 15);
        var otherDate  = new DateOnly(2026, 1, 14);

        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintStarted, Guid.NewGuid(),
            targetDate.ToDateTime(new TimeOnly(10, 0), DateTimeKind.Utc),
            OwnerId));

        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintStarted, Guid.NewGuid(),
            otherDate.ToDateTime(new TimeOnly(10, 0), DateTimeKind.Utc),
            OwnerId));

        var result = await _sut.Handle(new GetJournalByDateQuery(targetDate));

        Assert.Single(result.Entries);
    }

    [Fact]
    public async Task Should_ReturnMultipleEntries_When_DateHasMultipleEvents()
    {
        var date = new DateOnly(2026, 1, 15);
        var baseTime = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        _journalRepo.Entries.Add(JournalEntry.Create(JournalEventType.SprintStarted,   Guid.NewGuid(), baseTime.AddHours(9), OwnerId));
        _journalRepo.Entries.Add(JournalEntry.Create(JournalEventType.SprintCompleted, Guid.NewGuid(), baseTime.AddHours(9).AddMinutes(25), OwnerId));
        _journalRepo.Entries.Add(JournalEntry.Create(JournalEventType.BreakCompleted,  Guid.NewGuid(), baseTime.AddHours(9).AddMinutes(30), OwnerId));

        var result = await _sut.Handle(new GetJournalByDateQuery(date));

        Assert.Equal(3, result.Entries.Count);
    }

    [Fact]
    public async Task Should_PreserveSequence_When_EntryHasSequence()
    {
        var date = new DateOnly(2026, 1, 15);
        var occurredAt = date.ToDateTime(new TimeOnly(10, 0), DateTimeKind.Utc);
        _journalRepo.Entries.Add(JournalEntry.Create(JournalEventType.SprintStarted, Guid.NewGuid(), occurredAt, OwnerId, sequence: 3));

        var result = await _sut.Handle(new GetJournalByDateQuery(date));

        Assert.Equal(3, result.Entries[0].Sequence);
    }

    [Fact]
    public async Task Should_ReturnCorrectEventType_When_EntryExists()
    {
        var date = new DateOnly(2026, 1, 15);
        var occurredAt = date.ToDateTime(new TimeOnly(10, 0), DateTimeKind.Utc);
        _journalRepo.Entries.Add(JournalEntry.Create(JournalEventType.SprintCompleted, Guid.NewGuid(), occurredAt, OwnerId));

        var result = await _sut.Handle(new GetJournalByDateQuery(date));

        Assert.Equal(nameof(JournalEventType.SprintCompleted), result.Entries[0].EventType);
    }

    [Fact]
    public async Task Should_ListWorkedTasksOnStartedEntry_When_SprintEndsOnNextDay()
    {
        // Arrange
        var startDay = new DateOnly(2026, 1, 15);
        var startedAt = startDay.ToDateTime(new TimeOnly(23, 50), DateTimeKind.Utc);
        var endedAt = startedAt.AddMinutes(25);
        var session = CreateSprintWithLinkedTask("Write report", startedAt);
        session.Complete(endedAt);
        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintStarted, session.Id.Value, startedAt, OwnerId, sequence: 1));
        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintCompleted, session.Id.Value, endedAt, OwnerId, sequence: 1));

        // Act
        var result = await _sut.Handle(new GetJournalByDateQuery(startDay));

        // Assert
        var started = Assert.Single(result.Entries);
        Assert.Equal(nameof(JournalEventType.SprintStarted), started.EventType);
        Assert.Equal("Write report", Assert.Single(started.LinkedTasks).Title);
    }

    private PomodoroSession CreateSprintWithLinkedTask(string taskTitle, DateTime startedAt)
    {
        var task = DeveloperTask.Create(TaskTitle.Create(taskTitle).Value, null, startedAt, OwnerId);
        _taskRepo.Tasks.Add(task);

        var session = PomodoroSession.Create(PomodoroSessionType.Sprint, 25, OwnerId);
        session.Start(startedAt);
        session.LinkTask(task.Id);
        _sessionRepo.Sessions.Add(session);
        return session;
    }
}
