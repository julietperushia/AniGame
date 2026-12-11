# Terms, Rules, Privacy and Credits

AniGame is a **free, unofficial, non-commercial fan game made for learning**, inspired by the Discord card game
Anigame. It is not affiliated with Anigame, its team, Discord, AniList or any rights holder. Contact: Discord
**thisisjuli174**.

## Where the texts live

| Text | Source file (edit this one) | Shown |
|---|---|---|
| Terms of Service | [`Assets/Resources/Legal/terms.txt`](../../Assets/Resources/Legal/terms.txt) | In game, installer, next to the .exe |
| Rules | [`Assets/Resources/Legal/rules.txt`](../../Assets/Resources/Legal/rules.txt) | In game, installer, next to the .exe |
| Privacy | [`Assets/Resources/Legal/privacy.txt`](../../Assets/Resources/Legal/privacy.txt) | In game, installer, next to the .exe |
| Credits and notices | [`Assets/Resources/Legal/credits.txt`](../../Assets/Resources/Legal/credits.txt) | In game, next to the .exe |

Format: `# ` title, `## ` heading, `- ` bullet, other lines are paragraphs.

## In the game

- **First launch:** the TERMS & INFO panel opens as a gate over the first scene (`UI/TermsPanel.cs`): I AGREE to
  play, QUIT to leave; the game is paused meanwhile. The answer is kept per PC in PlayerPrefs
  (`AniGame.TermsAccepted` = `Legal.Version`).
- **Changing the Terms:** edit the texts, then change `Legal.Version` (`Scripts/Rules/Legal.cs`) to today's date:
  every player has to agree again on the next launch. Fixing a typo doesn't need a new version.
- **Reading them later:** SETTINGS › TERMS & INFO (button screen and the town's storage house) and the TERMS & INFO
  link in the bottom-right corner of the button screen. Tabs: Terms of Service, Rules, Privacy, Credits, Contact
  (with COPY DISCORD NAME).
- Bridge: `terms` opens the panel (play mode), `termsreset` makes this PC agree again.

## In releases

The Release Builder (`Editor/ReleaseBuilder.cs`) copies the four texts next to `AniGame.exe`
(`AniGame - Terms of Service.txt`, `- Rules.txt`, `- Privacy.txt`, `- Credits.txt`) and gives the installer a licence
page with Terms + Rules + Privacy (`Releases/installer/AniGame_Terms_<version>.txt`, Inno `LicenseFile`): the player
must accept them to install. The installer also shows `AppContact=Discord thisisjuli174`.

## Before sharing the game

- Fill in the missing authors in `credits.txt`: Minifolks Forest Animals, pixel_16_woods v2, the FreeEnvironment
  pack, the portal shard animation, "Twilight Battle" and the sound effects. Some of these licences require a credit.
- The name **AniGame** is very close to **Anigame**. The disclaimers help, but a more distinct name would avoid
  confusion with the real game.
- These texts are a plain-language starting point, not legal advice.
