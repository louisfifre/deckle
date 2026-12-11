using System;
using System.Collections.Generic;
using Deckle.Llm;

namespace Deckle.Llm.Rewrite.Views;

internal sealed class LlmOllamaContext
{
    public OllamaService? Service { get; set; }

    public IReadOnlyList<OllamaModel> Models { get; set; } = Array.Empty<OllamaModel>();

    public bool Available { get; set; }

    public event EventHandler? StateChanged;

    public void RaiseStateChanged() => StateChanged?.Invoke(this, EventArgs.Empty);
}
