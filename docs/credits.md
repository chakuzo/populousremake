# Game data and credits

[Installation](../README.md#install-on-windows-64-bit) · [Player guide](guide.md)

Populous Remake is an unofficial fan project. Bullfrog Productions developed *Populous: The Beginning*. Populous is a trademark of Electronic Arts Inc. [GOG](https://www.gog.com/en/game/populous_the_beginning) distributes the original game. The [Populous: Reincarnated development team](https://www.populous3.info/) maintains the 1.5 update.

## What the patch uses

| Source | What it supplies |
| :--- | :--- |
| Your updated GOG installation | Original levels, scenery, sprite and animation tables, voices, sound effects and music. The patch reads these locally while you play. |
| This project | The C# player, simulation, LAN features, shaders, interface artwork, character models and motion data. |
| Windows release | The compiled player, Unity and Mono runtime components, a launcher and offline guides. |

The Windows ZIP omits the original game, its sound banks and recordings, and the Enhanced Edition installer. Each player installs both prerequisites separately. Selecting `pop3_x64.exe` tells the patch where to find the data. It does not launch that executable.

## Artwork and tools

The project uses Unity’s Universal Render Pipeline. The character work includes procedural Blender models, rigs and motion, with additional model studies made using Tripo and Meshy via Higgsfield. The landscape and interface textures include artwork made with OpenAI image generation. The README’s island illustration is a separate vector drawing.

The original game, the community update and third-party components remain subject to their respective terms. This project does not grant permission to redistribute them. Please keep installed game files, extracted assets, original recordings and personal saves out of issues and pull requests.
