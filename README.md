# Chat Translated [![Download count](https://img.shields.io/endpoint?url=https://qzysathwfhebdai6xgauhz4q7m0mzmrf.lambda-url.us-east-1.on.aws/ChatTranslated)](https://github.com/kelvin124124/ChatTranslated) [![Crowdin](https://badges.crowdin.net/chattranslated/localized.svg)](https://crowdin.com/project/chattranslated)
A Dalamud plugin for the game FFXIV that allows users to translate in-game chat messages.

## Automatic chat

On installation or upgrade, the setup wizard lists the required files. **Next** and **I don't care** start background downloads for missing or damaged files. Close the wizard to defer. Use **Assets** in `/pchat config` to check files and **Re-download** to repair them. The [asset manifest](ChatTranslated/Translate/AssetManifest.cs) lists the download sources and SHA-256 checksums.

Select **Languages to translate** in `/pchat config`. The wizard downloads [MixLID](https://huggingface.co/kelpc/MixLid-onnx) once (177 MB). Detection runs locally. Eligible messages go to your translation provider.

## Translation services
- DeepL translate (Default)
  - The wizard also downloads [DeepLX for Windows x64](https://github.com/OwO-Network/DLX/releases) into a versioned folder under `DeepLX/` in the plugin configuration directory, regardless of the selected engine. Later loads reuse the file if its SHA-256 checksum matches.
  - The first uncached DeepL request verifies the executable again and starts DeepLX. It runs locally until plugin unload and sends text to DeepL for translation. No separate runtime installation is needed. Wine compatibility is unverified.
  - If DeepLX fails, the plugin tries the configured DeepL API key if available, then Microsoft and Google.
- OpenAI (requires API key)
- OpenAI compatible API (requires API key)
- LLM Proxy (Gemini model on openrouter)

## Commands
```/pchat wizard``` to open setup wizard
```/pchat``` to open main UI  
```/pchat config``` to open config UI  
```/pchat on``` and ```/pchat off``` to turn on/off plugin  
```/pchat integration``` to toggle chat integration (output translation in gane chat)

## Contribution
Translate the plugin via [Crowdin](https://crowdin.com/project/chattranslated).  
