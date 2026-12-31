# Chat Translated [![Download count](https://img.shields.io/endpoint?url=https://qzysathwfhebdai6xgauhz4q7m0mzmrf.lambda-url.us-east-1.on.aws/ChatTranslated)](https://github.com/kelvin124124/ChatTranslated) [![Crowdin](https://badges.crowdin.net/chattranslated/localized.svg)](https://crowdin.com/project/chattranslated)
A Dalamud plugin for the game FFXIV that allows users to translate in-game chat messages.

## Modes
- Light mode
  - Uses Google & Microsoft for language detection
- Standard mode
  - Downloads and use MixLID for language detection
  - Downloads DLX for keyless DeepL translation

## Translation engines
- Keyless DeepL translate (not available in Light mode)
- DeepL translation with a free API key
- Keyless Google and Microsoft translate
- OpenAI (requires API key)
- OpenAI compatible API (requires API key)
- LLM Proxy (Gemma 4 model)

## Commands
```/pchat wizard``` to open setup wizard
```/pchat``` to open main UI  
```/pchat config``` to open config UI  
```/pchat on``` and ```/pchat off``` to turn on/off plugin  
```/pchat integration``` to toggle chat integration (output translation in gane chat)

## Contribution
Translate the plugin via [Crowdin](https://crowdin.com/project/chattranslated).  
