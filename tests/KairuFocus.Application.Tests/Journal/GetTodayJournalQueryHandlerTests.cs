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
        var session = CreateSprintWithLinkedTask("Write report");
        session.Complete(DateTime.UtcNow);
        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintStarted, session.Id.Value, DateTime.UtcNow.AddMinutes(-25), OwnerId, sequence: 1));
        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintCompleted, session.Id.Value, DateTime.UtcNow, OwnerId, sequence: 1));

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
        var session = CreateSprintWithLinkedTask("Fix login bug");
        session.Interrupt(DateTime.UtcNow);
        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintStarted, session.Id.Value, DateTime.UtcNow.AddMinutes(-10), OwnerId, sequence: 1));
        _journalRepo.Entries.Add(JournalEntry.Create(
            JournalEventType.SprintInterrupted, session.Id.Value, DateTime.UtcNow, OwnerId, sequence: 1));

        // Act
        var result = await _sut.Handle(new GetTodayJournalQuery());

        // Assert
        var started = Assert.Single(result.Entries, e => e.EventType == nameof(JournalEventType.SprintStarted));
        var interrupted = Assert.Single(result.Entries, e => e.EventType == nameof(JournalEventType.SprintInterrupted));
        Assert.Empty(started.LinkedTasks);
        Assert.Equal("Fix login bug", Assert.Single(interrupted.LinkedTasks).Title);
    }

    private PomodoroSession CreateSprintWithLinkedTask(string taskTitle)
    {
        var task = DeveloperTask.Create(TaskTitle.Create(taskTitle).Value, null, DateTime.UtcNow, OwnerId);
        _taskRepo.Tasks.Add(task);

        var session = PomodoroSession.Create(PomodoroSessionType.Sprint, 25, OwnerId);
        session.Start(DateTime.UtcNow.AddMinutes(-25));
        session.LinkTask(task.Id);
        _sessionRepo.Sessions.Add(session);
        return session;
    }
}
