---
description: Every local model of the suite runs on one inference engine, ONNX today, and a new need adapts that engine instead of adding a second one.
---

# ADR-0011 — Run every local model on one inference engine, ONNX today

**Status** — proposed 2026-12-04

## Context

Deckle runs local models in several places, on more than one runtime. Speech recognition (Parakeet, `Deckle.Transcription.Parakeet`) and voice activity detection (Silero, `Deckle.Vad`) run through `Deckle.Inference.Onnx`, on the ONNX Runtime that the Windows App SDK ships as Windows ML, with its CPU and DirectML execution providers. The rewrite, and the autocorrect's paragraph correction that reuses it, reach a model through a provider: Ollama, or a server that speaks the OpenAI-compatible protocol (LM Studio, llama-server); Claude is a remote provider. The autocorrect's sentence judge (Qwen3-1.7B) ran on ONNX Runtime GenAI until it was removed on 2026-11-07, with its package (32cdd9ed5); the autocorrect runs no model of its own today.

New needs keep coming: mail triage, photo descriptions, a better correction model. Each one tends to bring its own runtime, and sessions keep proposing Ollama or llama.cpp for them. Every runtime is one more thing to install, update and understand on each machine, and one more way for the applications of the suite to differ.

## Decision

Every local model of the suite MUST run on one inference engine, the same for every application. Today that engine is ONNX: the ONNX Runtime that `Deckle.Inference.Onnx` wraps.

A new need MUST be met by adapting that engine to it: a model exported to ONNX, a session or execution setting. It MUST NOT add a second engine, Ollama, llama.cpp or another runtime. Nothing else is added around the engine.

This decision orders no migration. What reaches a model through a provider today keeps doing so until a later decision moves it.

Confidence is low on two points that nobody has verified. The rewrite has never run through ONNX in Deckle. That ONNX suits Windows better than the other engines is the maintainer's judgment, not a measurement: what is established is only that Windows ML ships an ONNX Runtime and Deckle uses it.

## Consequences

One runtime to install, update and learn, and any application of the suite loads a model the same way. Model choice narrows to what is published in ONNX or can be exported to it.

A generative model needs a decode loop. Deckle's only one on ONNX so far used ONNX Runtime GenAI, a package apart from the Windows ML runtime, and one process holds one `onnxruntime.dll` (`Directory.Packages.props`). How a generative model shares that runtime is not settled.

Three texts describe the present and stay as they are: the rewrite's glossary (`src/Deckle.Llm.Rewrite/GLOSSARY.md`) names Ollama as an engine, `scripts/setup/bootstrap-dev-env.ps1` offers to install Ollama, and the README describes the rewrite through Ollama and LM Studio.

The decision is to be reviewed when a need cannot be met on ONNX at an acceptable quality or latency, measured on the maintainer's own tasks; a new ADR then supersedes this one.

## Options considered

- **A. One engine per need** (ONNX for speech, Ollama or llama.cpp for language models) — each need gets the runtime best known for it, but the suite carries several engines. Rejected by the maintainer as heavy.
- **B. A set of shared model bricks**, one model per task, built before the applications — the first wording of this direction, on 2026-12-04. Rejected the same day for the same reason: the shared part is the engine, not a catalogue of models.
- **C. llama.cpp as the one engine** — the earlier lean of the local inference work, a single model behind llama-server. Speech already runs on ONNX, so it would leave two engines.
- **D. ONNX as the one engine (retained)** — the engine speech already uses, adapted to each new need.
