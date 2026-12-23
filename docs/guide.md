# Player guide

[Install the game and patch](../README.md#install-on-windows-64-bit) · [Controls](#controls) · [Play with friends](#play-with-friends) · [Saves and updates](#saves-and-updates)

## Setup help

You need **two folders**. The first holds the GOG game **and** Enhanced Edition. The second holds the extracted Remake patch. You can name them anything. For example, after setup you might see the following files.

```text
C:\GOG Games\Populous 3\
    pop3_x64.exe                  ← Select this if the patch asks
    data\
    levels\
    Sound\

C:\Games\Populous Remake\
    Play Populous Remake.cmd      ← Start here
    Start here.txt
    Game\
        PopulousRemake.exe
        How to play.txt
```

| What you see | What to do |
| :--- | :--- |
| The download contains `game`, `docs` and source files | Open [Releases](https://github.com/steenfatt/populousremake/releases/latest). Under **Assets**, choose the Windows x64 ZIP. GitHub also offers two source archives. |
| The launcher asks for the whole folder | Right-click the downloaded ZIP and choose **Extract All**. Keep **Play Populous Remake.cmd** beside **Game**. Windows may hide the `.cmd` extension. |
| The launcher won’t start | Open **Game → PopulousRemake.exe** directly. No Unity Editor, Git or Python installation is needed to play. |
| **Find your installation** | Choose **Browse** and select the updated game’s `pop3_x64.exe`. You can also paste the folder path and click **Continue**. |
| Only the original game was found, or `pop3_x64.exe` is missing | Run [PopRe’s Windows game update](https://www.populous3.info/) in the folder where [GOG](https://www.gog.com/en/game/populous_the_beginning) installed the game. Click **Find again**. |
| Missing maps, sounds or music | Repair the GOG installation first. Reapply Enhanced Edition in that same folder, then click **Find again**. Leave the data files there. |

<details>
<summary>Check the Windows download</summary>

To compare your download with the release, open PowerShell in the folder containing the ZIP and run the following command.

```powershell
Get-FileHash .\PopulousRemake-Windows-x64.zip -Algorithm SHA256
```

Compare the hash with the one in `PopulousRemake-Windows-x64.zip.sha256` on the same release. Letter case does not matter. If they differ, download both files again before opening the ZIP.

</details>

## Choose a game

Use the mouse or press **↑** and **↓** followed by **Enter** on the main menu. **Esc** takes you back.

| Menu | Where to start |
| :--- | :--- |
| **Play a skirmish** | Click **Start match** for one Easy opponent on compact **Ridges**. To add more opponents, use the **Player** column. **Camps** sets the number of starting positions, up to eight. |
| **Host a LAN game** or **Join a LAN game** | [Set up a room with friends](#play-with-friends) on the same local network. |
| **Original maps** | **Inferno** is the first available map. Select **Standard**, **Bonus spells**, **Full spellbook** or **Established village**, then **Play Inferno**. |
| **Training** | **First crossing** teaches worship and Land Bridge. Try **Small battle** for combat or **Prison rescue** to free your Shaman. **All spells** gives you a village and a full spellbook. |
| **Load game** | [Resume a save](#saves-and-updates) or reopen a LAN match for your friends. |

## Controls

In **Training → All spells → Start training**, select your Shaman, choose **Land Bridge** and click the opposite bank of a narrow channel. Once the ground rises, select a Brave and right-click the far bank.

| Action | Input |
| :--- | :--- |
| Select a follower or group | Left-click or drag a box. Hold **Shift** to change the selection. |
| Move, build, gather or attack | Right-click the destination or target. |
| Attack on the way | Press **A**, then right-click the destination. |
| Look around | Pan at the screen edges, turn with **Q** and **E**, zoom with the wheel. |
| See the globe | Press **Enter**. |
| Pause or resume | Press **P**. In a LAN match the host controls the clock. |
| See controls | Open **Settings → Controls** or press **F1** at the main menu. During a full match, **F1** opens the field guide. |

## Play with friends

Use the same Windows patch on each PC and connect to a trusted local network. Each person needs their own updated GOG installation. Enter a different player name on each PC.

1. **Host** — Select **Host a LAN game**, choose your local network address and enable **Show my name and room on the LAN** for discovery. Select **Open room**.
2. **Guests** — Select **Join a LAN game → Find rooms** and pick the host. You can also paste the host’s address and port and select **Join room**.
3. **Everyone** — Choose tribes and teams. For a free-for-all set every team to **None**. Guests select **Ready** after the last change. The host selects **Start match**.

Up to eight tribes can play, including the host and any computer opponents. For a first 2v2, try **Narrow straits**, **Standard**, **4 camps**, **Totems off** and seed `639025`. Select **Apply** and put the camps on each side on the same team.

**Room missing?** Use the host’s local IPv4 address. The address `127.0.0.1` only works on the host PC. The default game port is TCP 27846. Room discovery uses UDP 27847. Direct entry works without discovery.

Room keys, names and chat travel in plain text. Use a temporary room key and keep matches on a trusted LAN.

## Saves and updates

Use **Esc → Save match** in a skirmish, a hosted LAN game, **All spells** training or Inferno. To switch games, save first and return to the main menu. Choose **Load game** and select a tab. You can also press **←** or **→** to switch tabs and **↑** or **↓** to select a save.

- **Skirmish, LAN & training** holds solo matches, LAN matches and All spells. Choose **Resume match** for solo play. Only the host needs a LAN save. Select **Host saved game** and have friends rejoin with their original names. Press **P** to resume.
- **Original maps** holds Inferno saves, including your quicksave. During Inferno, **F9** saves and **F8** loads the quicksave.

Windows stores saves under `%USERPROFILE%\AppData\LocalLow\steenfatt\Populous Remake\Saves`. Back them up before updating. Extract a new patch to a fresh folder. Keep the old build for unfinished matches because save formats can change.

To remove the patch, close the game and delete only the folder you extracted for it. Your GOG installation, Enhanced Edition and local saves stay in their own locations.

For map recommendations, unit tactics and spell details, see [How to play](coastal-play.txt). The same guide is included in the Windows ZIP.

## Reporting a problem

Include the patch build, Windows version, Enhanced Edition build, the menu you chose and the exact error text. For skirmishes, include the map and seed if you have them. Remove personal paths, names, room keys and addresses. Leave installed game files, recordings and installers off the report.
