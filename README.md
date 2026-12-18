# Crystals (Кристаллы)

A small 3D arcade game: you are a fox in a moonlit yard. Collect all 12 crystals before the time runs out, and don't let the spiked balls hit you.

**Created by Abdulloh** ([@vosiqovabdulloh08-dev](https://github.com/vosiqovabdulloh08-dev))

![Menu](docs/menu.jpg)

## Download and play

1. Open [Releases](../../releases/latest) and download `Crystals-Windows.zip`.
2. Unpack the whole archive.
3. Run `Crystals.exe`.

Windows may show a blue "Unknown publisher" window, because the game has no paid signature. Press "More info", then "Run anyway".

The game runs on 64-bit Windows. The text in the game is in Russian.

## Controls

| Key | Action |
|---|---|
| WASD or arrows | Run |
| Space | Dash: the fox flies right through a ball |
| Esc | Pause and sound volume |
| R | Try again |
| Tab | Achievements (in the menu) |

## What is inside

- 5 levels: Quiet Yard, Rocks, Thorns, Hunter and Full Moon. Each one adds a new danger.
- 3 lives, 3 stars for every level, best times and 8 achievements.
- Saves by itself.

| Level 1 | Level 3 | Level 5 |
|---|---|---|
| ![](docs/level1.jpg) | ![](docs/level3.jpg) | ![](docs/level5.jpg) |

## How it was made

| | |
|---|---|
| Time | 3 days, 16–18 December 2026 |
| Main language | **C#**, about 2,100 lines |
| Also | **HLSL** for the night sky, **Python** for building the 3D models in Blender |
| Engine | Unity 6 (6000.6.12f1) with the Universal Render Pipeline |
| Unity packages | Cinemachine (camera), Input System (keys) |
| 3D models | Blender 5.3: the fox, balls, crystals, trees, rocks and walls |
| Sounds and music | Free CC0 files by Juhani Junkala and Kenney, see [CREDITS.md](CREDITS.md) |

### Where to look in the code

| File | What it does |
|---|---|
| `Assets/Scripts/Rules.cs` | All numbers and all 5 levels |
| `Assets/Scripts/Game.cs` | The game itself: fox, balls, crystals, lives |
| `Assets/Scripts/Game.World.cs` | Builds the yard, the forest and the light |
| `Assets/Scripts/Game.Screens.cs` | Menu, pause, win and lose screens |
| `Assets/Scripts/Save.cs` | Stars, records and achievements |
| `Assets/Scripts/SelfCheck.cs` | A bot that plays all the levels and checks the game |
| `Blender/*.py` | Scripts that make the 3D models |

### Open the project

Open the folder in Unity 6000.6.12f1. To build the game, run `Build.Run` from `Assets/Editor/Build.cs`:

```
Unity.exe -batchmode -quit -buildTarget StandaloneWindows64 -projectPath . -executeMethod Build.Run
```

---

## По-русски

Маленькая 3D-игра: лиса в ночном дворе собирает 12 кристаллов и уворачивается от шаров с шипами. 5 уровней, рывок сквозь шары, звёзды, рекорды и 8 достижений.

**Автор: Abdulloh.** Сделано за 3 дня, 16–18 декабря 2026 года, на языке C# в Unity 6. Модели сделаны в Blender, небо написано на HLSL.

**Как играть:** скачай `Crystals-Windows.zip` в разделе [Releases](../../releases/latest), распакуй весь архив и запусти `Crystals.exe`. Бегать: WASD или стрелки, рывок: пробел, пауза: Esc.
