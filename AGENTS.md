# Agent Guide — ChatTranslated

Dalamud plugin that translates FFXIV chat and Party Finder text. Solution: one project, x64, `Dalamud.NET.Sdk/15.0.0`, TFM `net10.0-windows7.0`. No test project in-repo (`ChatTranslated.Tests/` is gitignored).

## Build

```bash
dotnet build ChatTranslated.sln -p:EnableWindowsTargeting=true   # needed on non-Windows
```

Set `DALAMUD_HOME` or `DalamudLibPath` to the extracted [API 16 preview](https://github.com/goatcorp/dalamud-distrib/tree/main/api16). SDK 15 supplies the build tooling. The source manifest sets API 16. Packages: `GTranslate` 2.3.0, `SearchPioneer.Lingua` 1.0.5.

After copy, MSBuild `StripLinguaLanguageModels` keeps only `de;en;es;fr;ja;ko;zh` and fails if it removes nothing. CI-only `Secrets` / `EmbedSecrets` embed `PLOGON_SECRET_cfv5` as `ChatTranslated.Resources.cfv5.secret` when that env var is set.

## Message flow

```
Chat / PF / MainWindow / IPC
  → Message (ExtractText + Sanitize private-use → U+FFFD)
  → Chat path only: IsFilteredMessage, PhraseFilter lookup
  → DetectLanguageAsync (Online or Local)
  → Inclusive / Exclusive language gate (Chat path)
  → TranslationHandler.TranslateMessage (LRU cache, then provider)
  → OutputMessage → MainWindow + optional game chat ([CT] prefix)
```

| Entry | MessageSource | Trigger |
| --- | --- | --- |
| `ChatHandler` | `Chat` | Chat event |
| `Plugin.TranslatePF` | `PartyFinder` | PF context-menu Translate |
| `MainWindow.ProcessInputAsync` | `MainWindow` | Manual translate (+ reverse via MachineTranslate) |
| `IpcManager.IpcTranslateText` | `Ipc` | IPC `ChatTranslated.Translate` |

## Chat (`Chat/`)

**ChatHandler** — Subscribes to `IChatGui.ChatMessage`. Skips handled messages, disabled plugin, `[CT]` senders, unselected types, and duty when not enabled. Own messages go to the main window only. After filters and phrase lookup, runs the Inclusive/Exclusive ISO check, then translates.

- Context for LLM: only when `UseContext` and the engine is LLM (not DeepL / custom-target). Read on the **framework thread** via `IFramework.RunOnFrameworkThread` after detection. Uses `GetAddonByName<T>` for `AddonChatLog` / `AddonChatLogPanel`.
- Macro spam: same sender within 650ms (`TickCount`); prune map when size > 20.

**Message** — Chat uses Lumina `ReadOnlySeString`. Plain input from IPC, Party Finder and the main window stays literal. `CleanedContent` walks payloads: skip link interiors; `MacroCode.Fixed` is self-contained (**do not** skip following payloads). Private-use glyphs go through `PrivateUse` (U+FFFD in cleaned text; stripped from LLM context).

**PhraseFilter** — Embedded `phrases.json`. `TryFilter` may set `detectedIso` and/or `TranslatedContent`, or swallow emoticons (`true`). It does **not** print. ChatHandler applies the same language eligibility as for live translation before `OutputMessage`.

## Translation (`Translate/`)

**TranslationHandler** — Shared `HttpClient` (Happy Eyeballs, decompress, HTTP/3-or-lower, **20s** timeout). Disk-backed LRU (`OrderedDictionary`, max 120) keyed by `targetLanguage + '\0' + OriginalText`. Legacy text-only keys are dropped on load. Atomic save (temp file + move). Cache skips MainWindow and MachineTranslate results. Custom target language forces MachineTranslate.

**Provider selection (shipped)** — There is **no** `TranslationChain` / `FallbackChain`. `TranslateMessage` picks one primary:

- DeepL engine → `DeeplsTranslate` (oneshot web)
- LLM engine → `LLM_Provider`: `0` LLMProxy, `1` OpenAI, `2` OpenAICompatible

Each provider does **its own** fallback (typically via `TranslationHandler.FallbackToMachine`; Deepls may try DeepL API if a non-placeholder key is set). Failures return original text / null mode rather than throwing out of the handler.

**MachineTranslate** — Microsoft, then Google2. Yandex is used for **online detection** only.

**LanguageDetector** — Lingua over shipped (+ selected) models; optional download of missing ngrams (requires the full ngram set before treating a language as present). Inclusive mode builds from `SelectedSourceLanguages`; Exclusive from `KnownLanguages`. Online detection: Yandex → Google2 → Microsoft, then Lingua.

**LLMProxyTranslate** — Release key from embedded secret (`.Trim()` line endings); request build inside try/catch. Context normalized to string `"null"` or truncated to 1500 chars (newest lines). Do not assume worker sources live in this repo (`debug/` is gitignored).

## Utils / UI / IPC

- **Service** — IoC `[PluginService]` locator (+ windows/handlers). Includes `IFramework`.
- **GlyphFolder** / **ChatTwoDetector** — Fold unsupported AXIS glyphs unless Chat 2 has glyph coverage.
- **FormattedText** / **Loc.T** — Highlight tags in help text; shared UI string lookup.
- **Windows** — Config tabs, setup wizard, main window. Prefer ImRaii / `HelpMarker` for scoped UI.
- **IpcManager** — `ChatTranslated.Translate(text, context?, toLang)`.

## Configuration

Version `8`. Important flags: engines, detection source, Inclusive/Exclusive lists, chat integration, cache toggle, LLM/DeepL keys. Migrations and proxy URL force to `https://cfv5.kelpcc.com` live in `Plugin` ctor. When adding fields: default on `Configuration`, migrate with `Version < N` if needed, bump and `Save()`.

## Commands

`/pchat`, `/pchat config`, `/pchat wizard`, `/pchat on|off`, `/pchat integration`.

## Conventions

- Async: `async void` only for Dalamud event handlers; use `ConfigureAwait(false)` on library HTTP; UI/addon reads on the framework thread.
- Mostly static services + `Service` locator; `null!` for injected members.
- Generated regex (`[GeneratedRegex]`), file-scoped namespaces, collection expressions, Allman braces, prefer `var`.
- Naming: `*Tab`, `*Translate`, `*Settings`; regex methods end in `Regex`.

## Out of scope in this checkout

Local `debug/` worker, DevBridge MCP notes, and any `TranslationChain` design are **not** shipped here. Prefer documenting actual plugin behavior over aspirational pipelines.
