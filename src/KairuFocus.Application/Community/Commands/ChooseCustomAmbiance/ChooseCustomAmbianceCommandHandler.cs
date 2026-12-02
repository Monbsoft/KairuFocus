using KairuFocus.Application.Common;
using KairuFocus.Domain.Community;
using Monbsoft.BrilliantMediator.Abstractions.Commands;
using CommunityErrors = KairuFocus.Domain.Community.DomainErrors;

namespace KairuFocus.Application.Community.Commands.ChooseCustomAmbiance;

public sealed class ChooseCustomAmbianceCommandHandler : ICommandHandler<ChooseCustomAmbianceCommand, ChooseCustomAmbianceResult>
{
    private readonly IMemberProfileRepository _profileRepository;
    private readonly ICurrentUserService _currentUserService;

    public ChooseCustomAmbianceCommandHandler(
        IMemberProfileRepository profileRepository,
        ICurrentUserService currentUserService)
    {
        _profileRepository = profileRepository;
        _currentUserService = currentUserService;
    }

    public async Task<ChooseCustomAmbianceResult> Handle(
        ChooseCustomAmbianceCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUserService.CurrentUserId;

        var profile = await _profileRepository.GetByUserIdAsync(userId, cancellationToken);
        if (profile is null)
            return ChooseCustomAmbianceResult.Failure(CommunityErrors.Community.NotMember);

        var ambiance = CustomAmbiance.Create(command.Url, command.Label);
        if (ambiance.IsFailure)
            return ChooseCustomAmbianceResult.Failure(ambiance.Error);

        profile.ChooseCustomAmbiance(ambiance.Value);

        if (!await _profileRepository.TryUpdateAsync(profile, cancellationToken))
            return ChooseCustomAmbianceResult.Failure(CommunityErrors.Community.NotMember);

        return ChooseCustomAmbianceResult.Success();
    }
}
