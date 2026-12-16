using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using Deckle.Catalog;
using Deckle.Settings;

namespace Deckle.Transcription.Views;

// ── TranscriptionViewModel — the speech engine ─────────────────────────────────────
//
// The precision of the Parakeet encoder, read at each model load, so a change
// reaches the next load, after the idle unload or the restart the page's
// footer offers.
public partial class TranscriptionViewModel
{
    [ObservableProperty]
    public partial ParakeetEncoderPrecision ParakeetEncoder { get; set; }

    partial void OnParakeetEncoderChanged(ParakeetEncoderPrecision value)
    {
        if (_isSyncing) return;
        PushToSettings();
    }

    // FP32 is the default because FP16 can cost fidelity on French speech, and
    // FP16 only halves the memory (no speed gain on DirectML). The default reads
    // the EngineSettings POCO initializer, the single source the settings file
    // persists.
    public IReadOnlyList<SettingDescriptor> EncoderPrecisionSettings =>
    [
        Setting.Choice<ParakeetEncoderPrecision>("TranscriptionParakeetEncoderCard",
            () => ParakeetEncoder,
            value => ParakeetEncoder = value,
            [
                (ParakeetEncoderPrecision.Fp32, "TranscriptionParakeetEncoderFp32"),
                (ParakeetEncoderPrecision.Fp16, "TranscriptionParakeetEncoderFp16"),
            ],
            isAdvanced: true,
            defaultValue: () => new EngineSettings().ParakeetEncoder),
    ];
}
