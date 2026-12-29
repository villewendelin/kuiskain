# Kuiskain user guide

Kuiskain turns your speech into text. The text appears where your cursor is: in a message, an email, a document or a search field.

[Suomeksi](KAYTTOOHJE.md) · [Download and install](README.en.md)

## Your first dictation

1. Click where you want the text.
2. Hold the dictation key. It is the **right ⌘** on a Mac and the **right Ctrl** on Windows.
3. Speak normally.
4. Let go. The text appears at your cursor.

<p align="center"><img src="kuvat/aanittaa.png" width="260" alt="A small window at the bottom of the screen shows that Kuiskain is listening"></p>

A small window at the bottom of the screen shows when Kuiskain is listening.

## Keys

| What you want | Mac | Windows |
|---|---|---|
| Dictate | Hold the right ⌘ | Hold the right Ctrl |
| Dictate hands-free | Tap the right ⌘ once. Tap again to stop. | Tap the right Ctrl once. Tap again to stop. |
| Start and stop another way | ⌥ Space | Ctrl + Alt + Space |
| Cancel | Esc | Esc |

Use hands-free for long dictations. It stops by itself after a minute of silence, and your text waits under **Dictations** in the menu. One dictation can last up to 30 minutes.

## Getting good text

- Speak in full sentences at your own pace. Kuiskain adds the punctuation.
- Pause for a moment after you press the key, so the first word is not cut off.
- Choose the language you speak in Settings.
- In a noisy place, keep the microphone close.

## When a word comes out wrong

Open the Kuiskain menu from the microphone icon. It is at the top of the screen on a Mac and next to the clock on Windows. If you do not see it on Windows, click the **^** arrow next to the clock.

- **One word was wrong:** open **Dictations**, press **Correct a word** and type the right form. Kuiskain remembers it.
- **You often use names or special terms:** add them to **Vocabulary**.

## The most useful settings

| Setting | What it does |
|---|---|
| Hold and speak | Changes the dictation key |
| Start and stop | Changes the shortcut |
| Press Enter after the text | Sends your message as soon as you stop speaking |
| Language I speak | Choose your language or let Kuiskain detect it |
| Offline backup | Downloads a model that keeps dictation working when the internet does not |
| Keep recordings | How long audio stays on your computer |

## No text?

| What you see | What to do |
|---|---|
| Nothing happens when you press the key (Mac) | Open System Settings → Privacy & Security → Accessibility and switch Kuiskain on |
| Nothing happens when you press the key (Windows) | Some keyboards have no right Ctrl key. Press Ctrl + Alt + Space, or change the key in Settings |
| The text is on the clipboard | You switched apps before the text was ready. Paste it: ⌘V on a Mac, Ctrl + V on Windows |
| The dictation failed | Your audio is saved. Open **Dictations** and press the circular arrow (Transcribe again) |
| API key not accepted | Create a new ElevenLabs key and allow Speech to Text |
| Another app reacts to the same key | Change the key in Settings |

If the problem continues, tell us on the [Issues page](https://github.com/villewendelin/kuiskain/issues). Never include your key.

## Uninstalling

- **Mac:** first remove the key, the model and your dictations in Settings. Then choose Quit Kuiskain in the menu and move the app from Applications to the Trash.
- **Windows:** open Settings → Apps and uninstall Kuiskain.
