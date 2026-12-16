using CommunityToolkit.Mvvm.ComponentModel;

namespace Deckle.Orchestration;

public sealed partial class MonitorHdrRow : ObservableObject
{
    private readonly Action<MonitorHdrRow, HdrRule> _onRuleChanged;

    private bool _syncing;

    public string Device { get; }

    public string FriendlyName { get; }

    public string AccessibleName => OrchestrationText.Format(
        "OrchestrationPage_MonitorHdr_NameFormat", FriendlyName);

    [ObservableProperty]
    public partial int RuleIndex { get; set; }

    public MonitorHdrRow(string device, string friendlyName, HdrRule rule, Action<MonitorHdrRow, HdrRule> onRuleChanged)
    {
        Device = device;
        FriendlyName = friendlyName;
        _onRuleChanged = onRuleChanged;
        Apply(rule);
    }

    public void Apply(HdrRule rule)
    {
        _syncing = true;
        try
        {
            RuleIndex = (int)rule;
        }
        finally
        {
            _syncing = false;
        }
    }

    partial void OnRuleIndexChanged(int value)
    {
        if (value < 0 || _syncing) return;
        _onRuleChanged(this, (HdrRule)value);
    }
}
