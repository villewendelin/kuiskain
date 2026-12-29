<p align="center"><img src="kuvat/kuvake.png" width="110" alt=""></p>
<h1 align="center">Kuiskain</h1>
<p align="center"><b>Hold a key, speak, let go. The text appears at your cursor in any app.</b><br>
Free and open source dictation for Mac and Windows. · <a href="README.md">Suomeksi</a></p>

<p align="center">
<a href="https://github.com/villewendelin/kuiskain/releases/latest/download/Kuiskain-Mac.dmg"><b>⬇ Download for Mac</b></a>
&nbsp;&nbsp;·&nbsp;&nbsp;
<a href="https://github.com/villewendelin/kuiskain/releases/latest/download/Kuiskain-Windows.exe"><b>⬇ Download for Windows</b></a>
</p>

<p align="center"><img src="kuvat/aanittaa.png" width="260" alt="The small window shows that Kuiskain is listening"></p>

*Kuiskain* comes from the Finnish word for whispering. It works in many languages and has extra clean-up rules for spoken Finnish.

## Install on a Mac

You need a Mac with Apple silicon (M1 or newer) and macOS 15 or newer. Check both in the Apple menu under **About This Mac**.

1. Open **Kuiskain-Mac.dmg** and drag Kuiskain to **Applications**.
2. Open Kuiskain from Applications. Your Mac blocks it the first time, because Apple has not reviewed the app. Press **Done**, not the highlighted **Move to Trash** button.
3. Open **System Settings → Privacy & Security**, scroll down and press **Open Anyway** next to Kuiskain. Press it again in the next window and confirm with your Mac password or fingerprint. You only do this once.
4. Kuiskain guides you through the rest: two permissions, the recognition method and a test.

## Install on Windows

You need 64-bit Windows 10 or 11.

1. Open **Kuiskain-Windows.exe**. If Edge stops the download, open **⋯** next to it and choose **Keep**, **Show more** and **Keep anyway**.
2. Windows may warn about an unknown publisher. Press **More info** and then **Run anyway**.
3. Kuiskain guides you through the rest.

## How to use it

Hold the **right ⌘** (Mac) or the **right Ctrl** (Windows), speak and let go. You can change the key in Settings, and Kuiskain can press Enter to send your message.

**[Read the user guide](GUIDE.md)**: keys, vocabulary, settings and help if something does not work.

<p align="center"><img src="kuvat/settings.png" width="560" alt="Kuiskain settings"></p>

## Two ways to turn speech into text

| | Your own ElevenLabs key | No key, on your computer |
|---|---|---|
| Speed | Almost instant | A few seconds on a Mac. Slow on Windows: even a short sentence can take 5–20 seconds |
| Accuracy | Best | More mistakes |
| Price | The free tier is enough to try it, then [ElevenLabs pricing](https://elevenlabs.io/pricing/api) | Free |
| Where your audio goes | ElevenLabs, with your vocabulary | Nowhere |

Get a key from the [ElevenLabs API keys page](https://elevenlabs.io/app/settings/api-keys). Allow only **Speech to Text**. Do not share your key.

## Privacy

- Kuiskain listens only while you dictate. If the key turns out to be part of an ordinary shortcut such as ⌘C, the recording is discarded.
- Your dictations, recordings, vocabulary and key are saved on your computer only.
- With an ElevenLabs key, your audio and vocabulary are sent to ElevenLabs while you speak. A dictation of more than a second that you cancel may already have been sent. ElevenLabs handles them under [its own terms](https://elevenlabs.io/privacy-policy).
- Without a key, your audio never leaves your computer.
- The app collects no usage data. It connects only to ElevenLabs (if you use a key), Hugging Face (when you download the model) and GitHub (when it checks for a new version).

## Build it yourself

- **Mac:** `xcode-select --install`, then `mac/tyokalut/rakenna.sh`. The app is in `mac/rakennettu`.
- **Windows:** .NET 10 SDK, then `windows/rakenna.ps1`.

## License

[MIT](LICENSE). On-device recognition uses [whisper.cpp](https://github.com/ggml-org/whisper.cpp) (MIT) and OpenAI's Whisper model (MIT). All libraries: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
