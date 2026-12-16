using System.Net.Http;
using Deckle.Folders;
using Deckle.Llm;
using Deckle.Llm.Rewrite;

namespace Deckle.Folders.App;

internal sealed class LlmPhotoDescriptionModel : IPhotoDescriptionModel
{
    internal static readonly TimeSpan PhotoDeadline = TimeSpan.FromMinutes(5);

    private const double Temperature = 0.2;

    private const string Label = "photo-description";

    private readonly Func<PhotoDescriptionModelChoice?> _choice;
    private readonly Func<IReadOnlyList<LlmProvider>> _providers;
    private readonly IGenerationEngineResolver _engines;
    private readonly TimeProvider _clock;
    private readonly TimeSpan _deadline;

    internal LlmPhotoDescriptionModel(
        Func<PhotoDescriptionModelChoice?> choice,
        Func<IReadOnlyList<LlmProvider>> providers,
        IGenerationEngineResolver engines,
        TimeProvider? clock = null,
        TimeSpan? deadline = null)
    {
        _choice = choice;
        _providers = providers;
        _engines = engines;
        _clock = clock ?? TimeProvider.System;
        _deadline = deadline ?? PhotoDeadline;
    }

    public static LlmPhotoDescriptionModel Create(string moduleDirectory)
    {
        var choices = new PhotoDescriptionModelChoiceStore(moduleDirectory);
        Func<IReadOnlyList<LlmProvider>> providers = () => LlmSettingsService.Instance.Current.Providers;
        return new LlmPhotoDescriptionModel(choices.Read, providers, LlmProviderEngines.CreateDefault(providers));
    }

    public PhotoDescriptionFailure? Readiness() => Resolve(out _, out _, out _);

    public async Task<PhotoDescriptionResult> DescribeAsync(byte[] jpeg, string prompt, CancellationToken cancellationToken)
    {
        if (Resolve(out PhotoDescriptionModelChoice? choice, out _, out IGenerationEngine? engine) is { } notReady)
            return Failed(notReady);

        var request = new GenerationRequest(
            Model: choice!.Model,
            SystemPrompt: "",
            UserText: prompt,
            Label: Label,
            Temperature: Temperature,
            Image: new GenerationImage(jpeg, "image/jpeg"));

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(_deadline);
        try
        {
            GenerationResult result = await Task.Run(() => engine!.Generate(request, deadline.Token), deadline.Token);
            if (string.IsNullOrWhiteSpace(result.Text)) return Failed(PhotoDescriptionFailure.Other);
            return PhotoDescriptionResult.Of(new PhotoDescription(result.Text, choice.Model, _clock.GetLocalNow()));
        }
        catch (Exception ex)
        {
            return Failed(KindOf(ex, cancellationToken));
        }
    }

    private PhotoDescriptionFailure? Resolve(
        out PhotoDescriptionModelChoice? choice, out LlmProvider? provider, out IGenerationEngine? engine)
    {
        provider = null;
        engine = null;
        choice = _choice();
        if (choice is not { IsComplete: true }) return PhotoDescriptionFailure.NoModelChosen;

        string providerId = choice.ProviderId;
        provider = _providers().FirstOrDefault(p => p.Id == providerId);
        if (provider is not { Enabled: true }) return PhotoDescriptionFailure.NoModelChosen;
        if (provider.Kind == LlmProviderKind.Claude || !LocalEndpoint.IsLoopback(provider.Endpoint))
            return PhotoDescriptionFailure.EndpointNotLocal;

        engine = _engines.Resolve(provider.Id);
        return engine is null ? PhotoDescriptionFailure.NoModelChosen : null;
    }

    internal static PhotoDescriptionFailure KindOf(Exception ex, CancellationToken caller) => ex switch
    {
        OperationCanceledException when caller.IsCancellationRequested => PhotoDescriptionFailure.Stopped,
        OperationCanceledException => PhotoDescriptionFailure.Other,
        LocalEndpointRequiredException => PhotoDescriptionFailure.EndpointNotLocal,
        ImageInputNotSupportedException => PhotoDescriptionFailure.ImagesNotSupported,
        HttpRequestException { StatusCode: null } => PhotoDescriptionFailure.ServerUnreachable,
        _ => PhotoDescriptionFailure.Other,
    };

    private static PhotoDescriptionResult Failed(PhotoDescriptionFailure failure) => PhotoDescriptionResult.Failed(failure);
}
