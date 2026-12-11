using KairuFocus.Application.Journal.Queries.GetTodayJournal;
using KairuFocus.Application.Tests.Common;
using KairuFocus.Application.Tests.Pomodoro;
using KairuFocus.Application.Tests.Tasks;
using KairuFocus.Domain.Identity;
using KairuFocus.Domain.Journal;
using KairuFocus.Domain.Pomodoro;
using KairuFocus.Domain.Tasks;
using Microsoft.Extensions.Logging.Abstractions;

namespace KairuFocus.Application.Tests.Journal;

public sealed class GetTodayJournalQueryHandlerTests
{
    private static readonly UserId OwnerId = FakeCurrentUserService.TestUserId;

    private readonly FakeJournalEntryRepository _journalRepo = new();
    private readonly FakePomodoroSessionRepository _sessionRepo = new();
    private readonly FakeTaskRepository _taskRepo = new();
    private readonly GetTodayJournalQueryHandler _sut;

    public GetTodayJournalQueryHandlerTests() =>
        _sut = new GetTodayJournalQueryHandler(
            _journalRepo,
            _sessionRepo,
            _taskRepo,
            new FakeCurrentUserService(),
            NullLogger<GetTodayJournalQueryHandler>.Instance);

    [Fact]
    public async Task Should_ReturnTodayEntry_When_EntryOccurredToday()
    {
        // Arrange
        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintStarted, Guid.NewGuid(), DateTime.UtcNow, OwnerId));

        // Act
        var result = await _sut.Handle(new GetTodayJournalQuery());

        // Assert
        Assert.Single(result.Entries);
    }

    [Fact]
    public async Task Should_ReturnEmptyList_When_NoEntryToday()
    {
        // Act
        var result = await _sut.Handle(new GetTodayJournalQuery());

        // Assert
        Assert.Empty(result.Entries);
    }

    [Fact]
    public async Task Should_NotReturnYesterdayEntry_When_FilteringByToday()
    {
        // Arrange
        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintStarted, Guid.NewGuid(), DateTime.UtcNow, OwnerId));
        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintStarted, Guid.NewGuid(), DateTime.UtcNow.AddDays(-1), OwnerId));

        // Act
        var result = await _sut.Handle(new GetTodayJournalQuery());

        // Assert
        Assert.Single(result.Entries);
    }

    [Fact]
    public async Task Should_NotReturnOtherUserEntry_When_FilteringByCurrentUser()
    {
        // Arrange
        var otherUser = UserId.New();
        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintStarted, Guid.NewGuid(), DateTime.UtcNow, OwnerId));
        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintStarted, Guid.NewGuid(), DateTime.UtcNow, otherUser));

        // Act
        var result = await _sut.Handle(new GetTodayJournalQuery());

        // Assert
        Assert.Single(result.Entries);
    }

    [Fact]
    public async Task Should_ReturnMultipleEntries_When_SeveralOccurredToday()
    {
        // Arrange
        _journalRepo.Entries.Add(JournalEntry.Create(JournalEventType.SprintStarted, Guid.NewGuid(), DateTime.UtcNow, OwnerId));
        _journalRepo.Entries.Add(JournalEntry.Create(JournalEventType.SprintCompleted, Guid.NewGuid(), DateTime.UtcNow, OwnerId));
        _journalRepo.Entries.Add(JournalEntry.Create(JournalEventType.BreakCompleted, Guid.NewGuid(), DateTime.UtcNow, OwnerId));

        // Act
        var result = await _sut.Handle(new GetTodayJournalQuery());

        // Assert
        Assert.Equal(3, result.Entries.Count);
    }

    [Fact]
    public async Task Should_MapEventType_When_EntryExists()
    {
        // Arrange
        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintCompleted, Guid.NewGuid(), DateTime.UtcNow, OwnerId));

        // Act
        var result = await _sut.Handle(new GetTodayJournalQuery());

        // Assert
        Assert.Equal(nameof(JournalEventType.SprintCompleted), result.Entries[0].EventType);
    }

    [Fact]
    public async Task Should_ListWorkedTasksOnlyOnCompletedEntry_When_SprintHasLinkedTasks()
    {
        // Arrange
        var startedAt = TodayAt(hour: 9);
        var endedAt = startedAt.AddMinutes(25);
        var session = CreateSprintWithLinkedTask("Write report", startedAt);
        session.Complete(endedAt);
        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintStarted, session.Id.Value, startedAt, OwnerId, sequence: 1));
        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintCompleted, session.Id.Value, endedAt, OwnerId, sequence: 1));

        // Act
        var result = await _sut.Handle(new GetTodayJournalQuery());

        // Assert
        var started = Assert.Single(result.Entries, e => e.EventType == nameof(JournalEventType.SprintStarted));
        var completed = Assert.Single(result.Entries, e => e.EventType == nameof(JournalEventType.SprintCompleted));
        Assert.Empty(started.LinkedTasks);
        Assert.Empty(started.LinkedTaskTitles);
        Assert.Equal("Write report", Assert.Single(completed.LinkedTasks).Title);
        Assert.Equal("Write report", Assert.Single(completed.LinkedTaskTitles));
    }

    [Fact]
    public async Task Should_ListWorkedTasksOnInterruptedEntry_When_SprintIsInterrupted()
    {
        // Arrange
        var startedAt = TodayAt(hour: 9);
        var endedAt = startedAt.AddMinutes(10);
        var session = CreateSprintWithLinkedTask("Fix login bug", startedAt);
        session.Interrupt(endedAt);
        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintStarted, session.Id.Value, startedAt, OwnerId, sequence: 1));
        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintInterrupted, session.Id.Value, endedAt, OwnerId, sequence: 1));

        // Act
        var result = await _sut.Handle(new GetTodayJournalQuery());

        // Assert
        var started = Assert.Single(result.Entries, e => e.EventType == nameof(JournalEventType.SprintStarted));
        var interrupted = Assert.Single(result.Entries, e => e.EventType == nameof(JournalEventType.SprintInterrupted));
        Assert.Empty(started.LinkedTasks);
        Assert.Equal("Fix login bug", Assert.Single(interrupted.LinkedTasks).Title);
    }

    [Fact]
    public async Task Should_ListWorkedTasksOnStartedEntry_When_SprintIsStillRunning()
    {
        // Arrange
        var startedAt = TodayAt(hour: 9);
        var session = CreateSprintWithLinkedTask("Review PR", startedAt);
        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintStarted, session.Id.Value, startedAt, OwnerId, sequence: 1));

        // Act
        var result = await _sut.Handle(new GetTodayJournalQuery());

        // Assert
        var started = Assert.Single(result.Entries);
        Assert.Equal("Review PR", Assert.Single(started.LinkedTasks).Title);
        Assert.Equal("Review PR", Assert.Single(started.LinkedTaskTitles));
    }

    // The handler reads the current UTC day. Times relative to now (now - 25 min) fall on the
    // previous day just after midnight UTC, so the sprint is anchored at a fixed hour of today.
    private static DateTime TodayAt(int hour) => DateTime.UtcNow.Date.AddHours(hour);

    private PomodoroSession CreateSprintWithLinkedTask(string taskTitle, DateTime startedAt)
    {
        var task = DeveloperTask.Create(TaskTitle.Create(taskTitle).Value, null, DateTime.UtcNow, OwnerId);
        _taskRepo.Tasks.Add(task);

        var session = PomodoroSession.Create(PomodoroSessionType.Sprint, 25, OwnerId);
        session.Start(startedAt);
        session.LinkTask(task.Id);
        _sessionRepo.Sessions.Add(session);
        return session;
    }
}
