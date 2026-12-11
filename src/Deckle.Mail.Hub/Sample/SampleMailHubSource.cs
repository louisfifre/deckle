namespace Deckle.Mail.Hub;

public sealed class SampleMailHubSource(SampleScenario scenario) : IMailHubSource
{
    private readonly List<MailGesture> _applied = [];

    public SampleScenario Scenario { get; } = scenario;

    public IReadOnlyList<MailGesture> Applied => _applied;

    public MailHubSnapshot Load() => SampleWorld.Build(Scenario);

    public void Apply(MailGesture gesture) => _applied.Add(gesture);
}
