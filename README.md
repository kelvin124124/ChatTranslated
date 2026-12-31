# Chat Translated [![Download count](https://img.shields.io/endpoint?url=https://qzysathwfhebdai6xgauhz4q7m0mzmrf.lambda-url.us-east-1.on.aws/ChatTranslated)](https://github.com/kelvin124124/ChatTranslated) [![Crowdin](https://badges.crowdin.net/chattranslated/localized.svg)](https://crowdin.com/project/chattranslated)
A Dalamud plugin for the game FFXIV that allows users to translate in-game chat messages.

## Automatic chat

The setup wizard asks you to choose a mode. **Standard** (preselected) downloads MixLID and DeepLX and runs them on your PC, starting when the plugin loads. **Light** downloads nothing and uses online services. Nothing is downloaded until you confirm the choice in the wizard. You can switch under **Assets** in `/pchat config`. The [asset manifest](ChatTranslated/Translate/AssetManifest.cs) lists the download sources and SHA-256 checksums.

Select **Languages to translate** in `/pchat config`. In standard mode, [MixLID](https://huggingface.co/kelpc/MixLid-onnx) (177 MB) detects languages on your PC. In light mode, chat messages are sent to Microsoft for detection, or to Google if that fails. Eligible messages go to your translation provider.

## Translation services
- DeepL translate (Default)
  - In standard mode, [DeepLX for Windows x64](https://github.com/OwO-Network/DLX/releases) runs on your PC until the plugin unloads, and sends text to DeepL for translation. No separate runtime installation is needed. Wine compatibility is unverified.
  - In light mode, or if DeepLX fails, the plugin tries the configured DeepL API key if available, then Microsoft and Google.
- OpenAI (requires API key)
- OpenAI compatible API (requires API key)
- Gemma proxy (self-hosted, no API key needed)

## Commands
```/pchat wizard``` to open setup wizard
```/pchat``` to open main UI  
```/pchat config``` to open config UI  
```/pchat on``` and ```/pchat off``` to turn on/off plugin  
```/pchat integration``` to toggle chat integration (output translation in gane chat)

## Contribution
Translate the plugin via [Crowdin](https://crowdin.com/project/chattranslated).  
