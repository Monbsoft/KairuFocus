namespace KairuFocus.Application.Community.Commands.ChooseCustomAmbiance;

public sealed record ChooseCustomAmbianceResult
{
    public bool IsSuccess { get; init; }
    public string? Error { get; init; }

    private ChooseCustomAmbianceResult() { }

    public static ChooseCustomAmbianceResult Success() => new() { IsSuccess = true };

    public static ChooseCustomAmbianceResult Failure(string error) => new() { Error = error };
}
