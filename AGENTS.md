# Agent guide for ChatTranslated

ChatTranslated is a Windows x64 Dalamud plugin for FFXIV chat and Party Finder. The solution builds one plugin project under `ChatTranslated/`. Paths below are relative to the plugin project unless stated otherwise.

## Find the right entry point

All three paths construct a [Message](ChatTranslated/Chat/Message.cs). Only automatic chat uses channel filters, phrase lookups and source selection. Keep those checks in the chat path so that explicit translation requests still work with an empty source list.

| Entry point | Target and context | Where the result goes |
| --- | --- | --- |
| `ChatHandler.OnChatMessage` | Effective target, optional visible chat context | `ChatHandler.OutputMessage` writes to the main window and optionally game chat |
| `Plugin.TranslatePF` | Effective target, category tags and duty from `LookingForGroupDetail` | `TranslatePFAsync` calls the shared translator and `OutputMessage` |
| `MainWindow.ProcessInputAsync` | `SelectedMainWindowTargetLanguage`, literal `"null"` context | Sets the manual result, then calls `MachineTranslate` for a reverse translation into MixLID's primary input language, falling back to `EffectiveTargetLanguage` |

`TranslationHandler.TranslateMessage` writes the result onto the message. A phrase, a cache hit or a failed provider can leave `TranslationMode` unset. Use the caller's output path when diagnosing a missing result. Every request writes a debug log line with its source, processor and time.

## Ownership and lifetime

- [Plugin.cs](ChatTranslated/Plugin.cs) is the composition root. It creates `Utils/Service` through Dalamud IoC, loads the configuration, registers Chat 2 detection, creates the windows and chat handler, and hooks the UI, Party Finder context menu and `/pchat` command.
- `Plugin` owns the window system, config window, setup wizard, context menu item and chat handler. `Service` holds the main window, shared configuration and injected Dalamud services. The chat handler owns its subscription and same-sender timer map.
- Startup sets the UI culture, initializes missing channel selections, loads the disk cache and runs migrations. The wizard opens until `ShowedWizard` is saved. The migration to version 9 resets it, so existing users are asked to choose a mode once. It also clears the translation cache, because DeepL translated the old entries without context. If no source languages are selected when it first opens, it ticks the common ones, so skipping it still leaves chat translation working.
- `UseLocalAssets` is the consent for downloading and running MixLID and DeepLX: false is light mode, true is standard mode. It defaults to false because nobody has agreed yet. The wizard preselects standard on its first run, but only saves the mode and starts the download when the user leaves that step, so skipping earlier keeps light mode. The wizard and Assets tab share the same radio buttons. In standard mode, `AssetManager.Start` runs in the background at plugin load. It downloads missing files, loads the model and starts DeepLX. Switching to light mode cancels downloads, unloads the model and stops DeepLX. `AssetManager.Stop` waits for running work, so it can block for about a second while the model loads. Selecting standard again retries a failed setup.
- Shutdown unregisters Chat 2 callbacks, stops chat intake, waits for the detector's lock before disposing native resources, saves the cache, disposes the shared HTTP client, removes windows and removes the command. Preserve the chat handler's disposal checks across awaits. Provider calls can still be in flight.
- Read game UI pointers on the framework thread. Party Finder copies the description, recruiter, tags and duty into managed values before dispatching work. Chat context uses `IFramework.RunOnFrameworkThread`. Never retain an addon pointer across an await.

## Automatic chat flow

Follow [ChatHandler.cs](ChatTranslated/Chat/ChatHandler.cs) in order. Several branches finish before a provider is called.

1. Ignore handled events, a disabled plugin, senders containing `[CT]` and unselected chat types. Own messages and content-filtered messages go to main-window history only.
2. `IsFilteredMessage` trims the cleaned text, requires at least two UTF-16 units and either a matching Han character or two adjacent letters, then rejects pure links and standalone sound tags. Only surviving messages reach the same-sender macro check. A gap below 650 ms suppresses the line and refreshes the timer. When the map exceeds 20 entries, prune entries older than three seconds.
3. [PhraseFilter.cs](ChatTranslated/Chat/PhraseFilter.cs) normalizes the whole message against embedded `Chat/phrases.json`. A true return swallows a neutral match. A false return can still supply a detected ISO code, a target-specific translation, or both. The filter itself never prints. Its normalization also controls duplicate-output suppression, so test both uses after editing it.
4. A phrase ISO bypasses inference. Otherwise, a nonempty source list triggers `LanguageDetector.DetectAsync`. One eligible candidate is enough. The same source and target checks apply to static translations. An ineligible line goes to history using cleaned text.
5. For eligible lines without a static translation, collect context when applicable, then call `TranslateMessage` once. The cache lookup happens **after** context collection.
6. `OutputMessage` suppresses results that normalize to the original. Otherwise it appends the translation or `original || translation` to history. Chat integration can also print to the original channel. `Plugin.OutputTranslation` prefixes the sender with `[CT]` to prevent recursion.

`ChatIntegration` shows translations in game chat as `original || translation`, with the translation in lavender if `ChatIntegration_ColorTranslation` is on. With `ChatIntegration_Inline` (off by default), `InlineTranslation` shows a chat translation on the original line instead of printing a `[CT]` line. It hooks `RaptureLogModule.FormatLogMessage`, which the game calls for each line it draws, and replaces lines whose message bytes have a translation. `ChatTabIsPendingReload` makes the game draw the tabs again when a translation arrives. The stored chat stays untouched, so turning the option off or unloading restores the original lines. The hook is only enabled while the option is on. `TryShow` returns false, so the translation is printed as usual, when the hook could not be created, Chat 2 is loaded (it draws its own chat) or the message comes from Party Finder.

### Text representations

| Value | Contract |
| --- | --- |
| `OriginalContent` and `OriginalText` | The input `SeString` and its lazy `TextValue`. Providers and the cache use the original text. |
| `CleanedContent` | Concatenates text outside link payloads. `RawPayload` ends a link. `AutoTranslatePayload` is self-contained, so preserve text immediately following it. `PrivateUse` replaces each run of BMP private-use characters with U+FFFD. |
| `MixLidRuntime.DetectionText` | A temporary detector input with selected game codes and sound tags removed. Never overwrite the original, translation input or cache key with it. |
| `Context` | Separate optional provider input. With `UseContext` enabled and custom language disabled, automatic chat reads the active panel for the LLM engine and uses the channel's earlier lines in the same language for DeepL. |

For DeepL, `ChatHandler.RememberLine` keeps the last ten translatable messages of each chat type and language, without sender names. DeepL detects one language for the whole text, so lines in the target language, including English system messages, made it return the message untranslated. Names made it mistranslate words that resemble them. Japanese and Chinese share their lines, because Japanese without kana is often detected as Chinese.

The LLM context keeps the newest ten nonempty lines, including system lines. It strips private-use glyphs, represents linked objects with placeholders, collapses previous bilingual `[CT]` echoes to their original portion and appends duty or combat flags. An unavailable panel yields empty context.

## Local detection and language settings

- [LanguageDetector.cs](ChatTranslated/Translate/LanguageDetector.cs) owns the display-name to ISO map and the runtime. One lock serializes inference and disposal, because disposing the model during inference would crash the game. Loading and inference run on workers. `Unavailable` is true until the model loads and drives the Languages UI. Whenever the model is not loaded, `DetectAsync` sends the text to Microsoft, then to Google if that fails, and returns at most one language. Inference errors reach the caller, which logs them. There is no channel history.
- `MixLidRuntime.Predict` cleans the text, tokenizes it, runs the model once and votes. Token offsets are UTF-8 byte positions. Skip special, empty, duplicate and space-only spans. Inputs over 512 tokens return no candidates.
- `MixLidRuntime.Vote` ignores tokens won by NUM, PUNCT or SYM. Sum the remaining probability distributions by base language for the primary. A secondary qualifies when consecutive winning probabilities sum to at least 2.5, or 4.0 for English. An intervening language vote breaks the run. Unsupported winners stay unsupported.
- `ShouldTranslate` requires a selected source ISO different from the effective target. A selected secondary can qualify even when the primary is the target. Both Chinese source names map to `zh`. Keep both target scripts available. The same name map feeds the settings UI and DeepL target mappings.

## Translation routing and caching

[TranslationHandler.cs](ChatTranslated/Translate/TranslationHandler.cs) resolves an explicit target first, otherwise `Configuration.EffectiveTargetLanguage`. It checks the cache before choosing a provider. On a miss, `UseCustomLanguage` forces machine translation, including for callers with an explicit target.

| Setting | Primary and fallback |
| --- | --- |
| DeepL | `DeepLxTranslate` calls the local DeepLX helper. On failure it tries `DeepLTranslate` with a configured key, otherwise machine translation. |
| LLM provider 0 | `LLMProxyTranslate` uses the configured Debug key or trimmed embedded Release secret. A missing Release secret falls back to machine translation. |
| LLM provider 1 | `OpenAITranslate` uses the official endpoint, model and key. |
| LLM provider 2 | The same class uses the compatible endpoint, model and key. Official and compatible requests use different token-limit fields. |

Providers own their fallback logic. `FallbackToMachine` delegates to Google2, then Microsoft. If both fail, machine translation returns the original text and a null mode. Shared HTTP uses Happy Eyeballs, decompression, HTTP/3 or lower and a 20-second timeout. In `Translate/LLMTranslate.cs`, the proxy sends the literal string `"null"` for absent context and limits context to the newest 1,500 characters. The OpenAI path builds its own prompt and extracts the translation section.

DeepLX has no context field. `DeepLxTranslate` puts the earlier lines above the message with the placeholder `<x/>` on a line between them and keeps the text after it. If the result does not contain exactly one separator, the message is sent again alone. DeepL refuses more than 1,500 characters, so the oldest context is dropped until context and message fit in 1,450. A 429 response is retried once after two seconds. Only automatic chat sends context this way, because Party Finder and the main window use `Context` for other values. The DeepL API receives the lines in its own `context` field. Google ignores earlier lines, so machine translation gets none.

`DeepLxTranslate` owns the DeepLX process. In standard mode, `AssetManager.Start` starts it at plugin load on loopback port 1188, whatever the selected engine. Requests go straight to that port, and any failure uses the fallbacks. It is not restarted until the plugin reloads or the user selects standard again. With two game clients, the second process exits because the port is taken, and both clients use the first. Light mode and unload stop the process this client started. A process left over from a crash keeps the port and is reused.

**Cache behavior matters when debugging provider changes.** The locked 120-entry LRU uses `targetLanguage + "\0" + OriginalText`. Engine, provider, model, context and message source are absent from the key. The engine dropdown clears the cache. The LLM provider selector only saves configuration.

- When enabled, every entry point can read a hit. A hit sets `TranslatedContent` and returns immediately.
- Writes exclude manual-window messages, machine translations and null modes. The lock protects refresh, eviction and persistence. Network calls run outside it, so concurrent misses can issue duplicate requests.
- `translation_cache.json` lives in the plugin configuration directory. Loading drops legacy keys without a NUL separator. Saving writes a temporary file and moves it over the destination. Treat cache contents as private chat data.

### Downloaded files

- [AssetManifest.cs](ChatTranslated/Translate/AssetManifest.cs) lists the path, display name, link and uppercase SHA-256 of each file. All files live under the plugin configuration directory. The MixLID model comes from [our ONNX export](https://huggingface.co/kelpc/MixLid-onnx), its tokenizer and config from the [official repository](https://huggingface.co/nlpai-lab/MixLID), and DeepLX from [GitHub](https://github.com/OwO-Network/DLX).
- To upgrade, change the link, checksum, display name and folder together. Take both model files from the same commit, and the tokenizer and config from the official commit they were exported from. Link to a commit or release tag, never `main` or `latest`: an upstream update would otherwise fail the checksum and break downloads for every installed version.
- `int8.onnx` and its weights, `int8.onnx.data`, are built by `export_mixlid.py` in the Hugging Face repository. The script lists the official checkpoint and package versions. Rebuilding with them gives the same checksums, so anyone can verify the files. Keep its weights unsigned (`QUInt8`): on CPUs without VNNI, signed 8-bit weights overflow and most results are wrong. ONNX Runtime maps the separate weights file instead of copying it, which saves about 100 MB of memory. Do not convert to the ORT format: its byte order varies between exports, so the checksum could not be verified.
- `AssetManager` downloads missing files one at a time and moves each to its final path only after its checksum matches. An existing file counts as ready and is never hashed again, so each version needs its own folder.
- MixLID downloads and loads before DeepLX. Any failure ends the setup and is only logged. Detection and DeepL then use the online fallbacks. The re-download button on the Assets tab replaces every file, for example a damaged one.
- Downloads have no stall timeout. Switching to light mode and back restarts one.

## UI and configuration

`/pchat` opens the main window. `config` and `wizard` open their respective windows. `on` and `off` control automatic chat. `integration` toggles game chat output.

- `Windows/ConfigWindow.cs` hosts General, Languages, Chat Channels, Translation Engine and Assets. The six-step wizard reuses mode, source, target and engine controls. Update both surfaces when changing shared behavior. Keep localized labels separate from stored language names. Use `Resources`, `Loc.T`, `FormattedText`, ImRaii scopes and help markers consistently.
- `MainWindow.PrintToOutput` appends timestamped history under a lock. Drawing snapshots the history and rewraps it when its length or the available width changes. Game chat separately uses `GlyphFolder` for unsupported AXIS glyphs unless `ChatTwoDetector` sees a loaded Chat 2 with the extra glyphs, or a development build. No release has them yet, so the minimum version is a placeholder until [ChatTwo #192](https://github.com/Infiziert90/ChatTwo/pull/192) ships.
- Version 9 stores one `SelectedSourceLanguages` list. Legacy Inclusive selections carry over. `MigrateSourceLanguages` converts Exclusive settings to the complement of known ISO codes before the version bump. Pre-v7 migration uses the previous target as known. The plugin constructor also normalizes the proxy URL to `https://cfv5.kelpcc.com`.
- For settings changes, define defaults in `Configuration.cs`, migrate older versions when necessary, update the constructor's version check and save. Preserve serialized enum values and test migration with empty lists and both Chinese display names.

## Build and verification

Run from the repository root with a Dalamud installation or `DalamudLibPath`. The project targets `net10.0-windows7.0` through `Dalamud.NET.Sdk/15.0.0`. Dependencies include GTranslate 2.3.0, Microsoft.ML.OnnxRuntime 1.32.0 and Tokenizers.HuggingFace 3.23.1.

```powershell
dotnet build ChatTranslated.sln -c Debug
dotnet build ChatTranslated.sln -c Release -p:RestoreLockedMode=true
```

Add `-p:EnableWindowsTargeting=true` for cross-targeting. CI embeds `PLOGON_SECRET_cfv5` as `ChatTranslated.Resources.cfv5.secret` when set. Keep secrets, generated models and private replays out of Git.

The plugin resolves GTranslate, ONNX Runtime and the tokenizer through NuGet for `win-x64`. The ZIP includes the native runtime DLLs and excludes linker import libraries. In-game validation still covers addon reads, reloads, burst latency and frame impact. The ignored `debug/` workspace contains local experiments and worker material outside the shipped plugin.

Document types and members here instead of in `<summary>` comments. Use file-scoped namespaces, Allman braces, `var`, collection expressions and generated regex methods ending in `Regex`. Keep `async void` for event handlers and use `ConfigureAwait(false)` for library HTTP calls.
