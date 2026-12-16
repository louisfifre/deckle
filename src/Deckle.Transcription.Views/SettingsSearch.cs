using System.Collections.Generic;
using Deckle.Catalog;

namespace Deckle.Transcription.Views;

// ── SettingsSearch ────────────────────────────────────────────────────────────
//
// The module's contribution to the shell's cross-page search index: one
// SettingSearchEntry per findable card, one list per page. The composition root
// registers each list at boot beside the page's nav descriptor, and the index
// resolves each entry's text from this module's own PRI subtree without
// composing the page.
//
// The lists are DECLARED here, not derived from the manifests, on purpose. The
// composed cards live as instance properties on TranscriptionViewModel — reading them
// means constructing a ViewModel, which pulls in its boot side effects (settings
// load, capture-side wiring) and which the index must never do at boot. So a
// card's identity travels as its bare LabelKey, the same string the manifest
// carries and the composer stamps onto the built card's Tag: a LabelKey whose
// "/Header" and "/Description" resolve from Resources.resw.
//
// Granularity is one entry per TOP-LEVEL card, a fold's header included but not
// its children: a child sits behind a chevron, and often masked by runtime
// state (the VAD parameters while the detector is off, the corpus children
// while the corpus opt-in is off), so a hit on one could not be reliably
// brought into view. The fold's own card lands the user in the right region;
// the buried child concepts stay findable through that card's Keywords. The
// transient TranscriptionSetupInfoBar is not a setting — a not-provisioned
// call-to-action — so it is absent too.
//
// Maintenance contract: one top-level card on a page, one entry here. Add a
// card — composed or hand-authored — and it stays invisible to search until it
// gets a line below; a hand-authored card also needs its Tag="<LabelKey>" in
// the XAML so a hit can scroll to it.
public static class SettingsSearch
{
    // The module's General page, the Dictation node's first: the two cut
    // lengths (Segmentation), the streaming switch, the overlay and the
    // recording length ("While you speak"), then the encoder precision, the
    // models folder, the speech model folder, its model files and the GPU
    // switch (Model). The silence and noise filtering
    // fold is in no list: it shows in developer mode only, so a search never
    // offers it.
    public static IReadOnlyList<SettingSearchEntry> Entries { get; } =
    [
        // "Transcribe as you speak" — the streaming switch. The words of the
        // page's old names ("transcription", "streaming") and of the segmenter
        // still find it.
        new SettingSearchEntry
        {
            LabelKey = "TranscriptionStreamingEnabledCard",
            Keywords = ["transcription", "streaming", "realtime", "live", "segmenter", "utterance"],
        },

        new SettingSearchEntry
        {
            LabelKey = "TranscriptionCutSilenceCard",
            Keywords = ["silence", "pause", "cut", "send", "delay", "utterance", "segmenter"],
        },

        new SettingSearchEntry
        {
            LabelKey = "TranscriptionParagraphPauseCard",
            Keywords = ["paragraph", "pause", "line break", "new line", "silence"],
        },

        // "Show the overlay while recording" — the overlay group (fade / position
        // / transcript panel side ride under it as composed children).
        new SettingSearchEntry
        {
            LabelKey = "GeneralOverlayExpander",
            Keywords = ["hud", "indicator", "fade", "position", "transcript", "panel"],
        },

        // "Limit recording duration" — the group (switch + length in minutes),
        // hosted here but stored in the capture settings. "recording" is the
        // word of the Recording page it came from.
        new SettingSearchEntry
        {
            LabelKey = "RecordingLimitCard",
            Keywords = ["recording", "duration", "length", "limit", "minutes", "cap", "stop", "cut off", "time"],
        },

        new SettingSearchEntry
        {
            LabelKey = "TranscriptionParakeetEncoderCard",
            Keywords = ["encoder", "precision", "fp16", "fp32", "memory"],
        },

        // GPU acceleration (composed toggle).
        new SettingSearchEntry
        {
            LabelKey = "TranscriptionUseGpuCard",
            Keywords = ["directml", "hardware"],
        },

        // Models folder (composed Path).
        new SettingSearchEntry
        {
            LabelKey = "TranscriptionModelsDirCard",
            Keywords = ["directory", "path", "storage"],
        },

        new SettingSearchEntry
        {
            LabelKey = "TranscriptionParakeetFolderCard",
            Keywords = ["parakeet", "speech model", "folder", "directory", "path"],
        },

        new SettingSearchEntry
        {
            LabelKey = "TranscriptionParakeetFilesCard",
            Keywords = ["parakeet", "speech model", "files", "missing", "vocab"],
        },
    ];

    // The words section of the Lexicon page: the person's words and the switch
    // of the boost. Registered under that page with this module's assembly.
    public static IReadOnlyList<SettingSearchEntry> LexiconEntries { get; } =
    [
        new SettingSearchEntry
        {
            LabelKey = "LexiconAddCard",
            Keywords = ["vocabulary", "words", "names", "proper nouns", "dictionary",
                        "capital", "case", "hotwords", "heard", "forms", "replace"],
        },
        new SettingSearchEntry
        {
            LabelKey = "LexiconBoostCard",
            Keywords = ["boost", "bias", "favor"],
        },
    ];

    // The dictation corpus, composed in the Corpus section of Settings >
    // Diagnostics (TranscriptionTelemetryViewModel); registered under that page with
    // this module's assembly, where its words live. The WAV opt-in and its
    // content radio ride under it as composed children.
    public static IReadOnlyList<SettingSearchEntry> TelemetryEntries { get; } =
    [
        new SettingSearchEntry
        {
            LabelKey = "GeneralCorpusExpander",
            Keywords = ["corpus", "dataset", "recording", "training", "audio", "dictation", "transcription"],
        },
    ];
}
