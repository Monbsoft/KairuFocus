using KairuFocus.Domain.Identity;
using KairuFocus.Domain.Journal;
using KairuFocus.Domain.Pomodoro;
using KairuFocus.Domain.Tasks;

namespace KairuFocus.Application.Journal.Common;

internal static class JournalEntryMapper
{
    // The tasks worked during a sprint are listed once, on the entry that ends it:
    // listing them on the start entry too duplicated them in the timeline.
    // When the entries hold no end for a sprint (still running, ended on another day,
    // or its end entry was never written — ADR-023), the start entry keeps them.
    private static readonly HashSet<JournalEventType> SprintEndEventTypes =
    [
        JournalEventType.SprintCompleted,
        JournalEventType.SprintInterrupted,
    ];

    internal static async Task<List<JournalEntryViewModel>> MapToViewModelsAsync(
        IReadOnlyList<JournalEntry> entries,
        IPomodoroSessionRepository sessionRepository,
        ITaskRepository taskRepository,
        UserId userId,
        CancellationToken cancellationToken)
    {
        var allTasks = await taskRepository.GetAllAsync(userId, cancellationToken: cancellationToken);
        var taskLookup = allTasks.ToDictionary(t => t.Id.Value, t => t);

        var endedSprintIds = entries
            .Where(e => SprintEndEventTypes.Contains(e.EventType))
            .Select(e => e.ResourceId)
            .ToHashSet();

        bool ListsWorkedTasks(JournalEntry entry) =>
            SprintEndEventTypes.Contains(entry.EventType)
            || (entry.EventType == JournalEventType.SprintStarted && !endedSprintIds.Contains(entry.ResourceId));

        var sessionIds = entries
            .Where(ListsWorkedTasks)
            .Select(e => PomodoroSessionId.From(e.ResourceId))
            .Distinct()
            .ToList();

        var sessions = await sessionRepository.GetByIdsAsync(sessionIds, cancellationToken);
        var sessionLookup = sessions.ToDictionary(s => s.Id);

        var viewModels = new List<JournalEntryViewModel>(entries.Count);
        foreach (var entry in entries)
        {
            IReadOnlyList<string>? taskTitles = null;
            IReadOnlyList<JournalLinkedTaskViewModel>? linkedTasks = null;
            if (ListsWorkedTasks(entry))
            {
                var sessionId = PomodoroSessionId.From(entry.ResourceId);
                if (sessionLookup.TryGetValue(sessionId, out var session) && session.LinkedTaskIds.Count > 0)
                {
                    var matched = session.LinkedTaskIds
                        .Where(id => taskLookup.ContainsKey(id.Value))
                        .Select(id => taskLookup[id.Value])
                        .ToList();

                    taskTitles = matched.Select(t => t.Title.Value).ToList().AsReadOnly();
                    linkedTasks = matched
                        .Select(t => new JournalLinkedTaskViewModel(
                            t.Title.Value,
                            t.Tags.Select(tag => tag.Value).ToList().AsReadOnly()))
                        .ToList()
                        .AsReadOnly();
                }
            }
            viewModels.Add(JournalEntryViewModel.From(entry, taskTitles, linkedTasks));
        }

        return viewModels;
    }
}
