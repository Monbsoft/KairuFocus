using Monbsoft.BrilliantMediator.Abstractions.Commands;

namespace KairuFocus.Application.Community.Commands.ChooseCustomAmbiance;

/// <summary>The current member sets their own YouTube link (and optional name) as their ambiance.</summary>
public sealed record ChooseCustomAmbianceCommand(string? Url, string? Label) : ICommand<ChooseCustomAmbianceResult>;
