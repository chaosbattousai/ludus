# Ludus

**Less browsing. More playing.**

[Español](README.es.md)

A slim bar for your second monitor, with a drawer that holds every game you have installed, whichever store it came from. One click opens the drawer, another one starts the game.

![The bar, with temperatures, usage, FPS and clock, and the game being played below it](docs/images/playing.png)

<img src="docs/images/drawer.png" alt="The drawer, with the filters by tag and the covers of the installed games in three columns" width="420"> <img src="docs/images/random.png" alt="A random game, with its hours, its tags and the buttons Play and Another" width="420">

<img src="docs/images/week.png" alt="Your week: the time of each day and the most played games" width="844">

> **Alpha.** Made for one computer and now shared. It works there every day, but it has not been tried on many others.

## What it does

- Finds the games of **Steam, Xbox, EA and Ubisoft Connect** by itself, on every drive.
- Finds the games in **your own folders**: each subfolder is a game, and Ludus chooses its program.
- Gets the covers from Steam, for the games of every store, so they all look the same. You can also use your own image or paste a link.
- Gives each game its **tags**, such as action or racing, and filters by them.
- Knows the **hours** of each game: Steam says the ones of its games, and Ludus counts the rest while it is open.
- Shows **your week**: the time of each day and the games you played most.
- Searches as you type, keeps your **favorites** first and orders the rest by last session, name or hours.
- Offers a **random game** when you do not know what to play.
- Shows **CPU, GPU and RAM usage, temperatures and FPS** on the bar.
- Closes the window that EA and Ubisoft Connect put on your screen when a game ends.
- Keeps adult games out of sight behind a PIN.
- Speaks **English and Spanish**, and you can [add your language](TRANSLATING.md).
- Takes real space on the monitor, like the taskbar: maximized windows do not cover it.

It has no account, no ads and no telemetry, and it never asks for administrator rights.

## What you need

Only Windows is required. The rest is for the part you want to use.

| For | You need |
| --- | --- |
| Ludus itself | 64-bit Windows. Tested on Windows 11. .NET does not have to be installed |
| The bar | Any monitor. With two, it goes to the secondary one, and you can change it in **Settings**, **General** |
| Games of a store | That store installed, with your account signed in: Ludus asks it to start the game |
| Games without a store | A folder that follows [these rules](#folders-and-names) |
| Covers | Internet, only the first time for each game |
| Tags | Internet, once a month for each game |
| CPU and RAM usage | Nothing |
| GPU usage and temperature | An AMD graphics card with its driver |
| CPU temperature | An AMD Ryzen processor and [HWiNFO](https://www.hwinfo.com) (64-bit) open |
| FPS | [RivaTuner Statistics Server](https://www.guru3d.com/download/rtss-rivatuner-statistics-server-download/) open. If you have MSI Afterburner, you probably have it already |

HWiNFO and RivaTuner are free programs of other authors. Ludus does not include, install or open them. [How to set them up](#meters).

## Install

1. Download the zip from [Releases](../../releases) and extract it wherever you want to keep it.
2. Open `Ludus.exe`. The games of your stores show up by themselves.
3. If you have games without a store, add their folder: right-click the bar, **Settings**, **Folders**, **Add**.
4. To have the bar every time you turn on the computer, make it [start with Windows](#start-with-windows).
5. For temperatures and FPS, set up [HWiNFO and RivaTuner](#meters).

Windows may warn that it does not know the program, because it is not signed. Choose **More info**, then **Run anyway**. If you prefer, [build it yourself](#build).

## Use

| To | Do this |
| --- | --- |
| Open or close the drawer | Click the gamepad. Escape and a click outside close it too |
| Start a game | Click its cover |
| Keep a game at the top | Right-click its cover: **Add to favorites**. With favorites, the drawer has a filter for them |
| Show only one kind of game | The tags below the search. With several, only the games that have them all |
| Change the tags of a game | Right-click its cover: **Tags**. What you change is kept, whatever Steam says |
| Change the tags there are | **Settings**, **Tags**: their names and the tags of Steam that feed each one |
| Change the order | The button next to the search: **Last session**, **Name** or **Hours played** |
| See the hours and the last session of a game | Look at the corner of its cover |
| See what you played this week | The bars next to the search. The arrows go to other weeks |
| Correct what you played | **Settings**, **Sessions**: add, change or delete a session |
| Not know what to play | The die next to the search: a random game among the ones being shown |
| Hide, mark as NSFW or edit a game | Right-click its cover: **Hide**, **Mark as NSFW**, **Edit** |
| Open the settings, see the version or exit | Right-click the bar: **Settings**, **About**, **Exit** |
| Add a folder with games | **Settings**, **Folders**, **Add** |
| Change the monitor or the columns | **Settings**, **General** |
| Change the language | **Settings**, **General**, **Language**, **Save**. Without a choice, it uses the one of Windows |
| Change the colors | **Settings**, **General**, **Theme**, **Save**. Without a choice, it uses the one of Windows |
| Make it start with Windows | **Settings**, **General**, **Start with Windows**, **Save** |

New and deleted games are noticed when the bar starts and each time the drawer opens.

**Now playing** shows the game and session timer below the bar. Use the arrow to fit them into the bar or expand the banner again. Ludus remembers your choice. Opening the drawer temporarily hides the game.

When the game ends, the bar shows for 15 seconds how long you played and your total of the week. Change the time in **Settings**, **General**, **Seconds of the summary**; 0 turns it off.

Ludus writes down each session of one minute or more, for the games it recognizes while it is open. Older sessions are not known, not even the ones of Steam. Games that open with the same program, such as an emulator, have hours but no sessions. Hidden games have no sessions either. In a game of Steam, changing a session changes your week, not its total hours.

Ludus checks every 15 seconds. The timer starts when Ludus recognizes the game, even if you launched it elsewhere, and restarts if you reopen Ludus. Total hours come from the library. Private, hidden and unclassified games stay off the bar. Some games cannot be identified because Windows hides their program path.

**It opens the wrong program?** Right-click the cover, **Edit**, and choose another one in **Program or address**. Leave it empty to go back to the automatic one. If it keeps choosing an installer or a tool, add part of its name in **Exclusions**.

**A store installed a game in one of your own folders?** The folder stays yours and the game is listed with the others in it. If a store detected the folder first, add it by hand in **Folders**.

### Start with Windows

It is off until you turn it on:

1. Put `Ludus.exe` in the folder where it will stay, and open it from there.
2. Right-click the bar, **Settings**, **General**.
3. Check **Start with Windows** and press **Save**.

If you move the program later, open it once from its new folder. If it still does not start, look for Ludus in the **Startup apps** of the Windows Task Manager: it may be disabled there.

For temperatures and FPS from the start, make HWiNFO and RivaTuner start with Windows too, each one in its own settings.

## Folders and names

### Games of a store

There is nothing to name or set up. Ludus asks Windows or the store where the games are, on every drive.

| Store | Where it looks | What each game needs to have inside |
| --- | --- | --- |
| Steam | Every library that Steam knows, such as `D:\SteamLibrary` | Its `appmanifest_*.acf` in `steamapps` |
| Xbox | The games folder of each drive, normally `D:\XboxGames` | `Content\appxmanifest.xml` |
| EA | The folders of the games that Windows has as installed, such as `D:\EA Games` | `__Installer\installerdata.xml` |
| Ubisoft Connect | The folders that Ubisoft Connect wrote in Windows, such as `D:\Ubisoft Games` | `uplay_install.manifest` |

The stores create those files. Two things to keep in mind:

- Install EA and Ubisoft games inside a folder, `D:\EA Games\My Game`, and not in the root of the drive, `D:\My Game`.
- If a store folder is not detected and you add it by hand, it has to be called `XboxGames`, `EA Games` or `Ubisoft Games`. A Steam one has to contain `steamapps`. With any other name it is read as a folder of your own.

### Your own folders

For games without a store. Make one folder for all of them, with **one subfolder for each game**, and add the big one in **Settings**, **Folders**, **Add**.

```
D:\Games                     <- add this one
├── Hollow Knight            <- one game: this is its name in the drawer
│   ├── hollow_knight.exe
│   └── ...
└── Stardew Valley
    ├── Stardew Valley.exe
    └── ...
```

- **Name the subfolder like the game in Steam, in English.** That name is shown in the drawer and is used to search for the cover. Capitals, accents and symbols do not matter. The beginning of the name is enough, but anything extra gets in the way:

  | Folder | Cover |
  | --- | --- |
  | `Hollow Knight` | Found |
  | `hollow knight` | Found |
  | `Hollow Knight v1.5` | Not found |
  | `Hollow Knight [GOG]` | Not found |
  | `HK` | Not found, or the one of another game |

- The subfolder must have the game already installed or extracted, with its `.exe` at any depth. Ludus chooses the largest one that is not an installer or a tool.
- Do not group the games in more levels. In `D:\Games\RPG\My Game`, `RPG` would be taken for a game. Add `D:\Games\RPG` instead of `D:\Games`.
- A `.exe` loose in `D:\Games`, without its own subfolder, is not seen.
- You can add several folders, on several drives, but not a whole drive, nor one folder inside another. Do not repeat the name of a game between them.
- Moving a game to another of your folders keeps its settings. Renaming its subfolder makes it a new game.
- Hidden folders are skipped.

**You cannot rename the folder?** Right-click the cover, **Edit**, and change **Name**, or choose the cover yourself: a JPG or PNG image, or a link to one. Vertical covers of 600 × 900 fit exactly.

**A single game, or one of Epic, GOG or Battle.net?** Add it in **Settings**, **Games**, **Add**, with its program or with the address that opens it.

## Meters

What is not available is not shown, and each meter can be turned off or moved in **Settings**, **Meters**.

### CPU temperature, with HWiNFO

Windows only gives this temperature to programs with administrator rights, so Ludus reads it from HWiNFO.

1. Install [HWiNFO](https://www.hwinfo.com), the 64-bit one, and open it in **Sensors-only** mode.
2. In the sensors window, open the settings and go to the **HWiNFO Gadget** tab.
3. Turn on **Enable reporting to Gadget**.
4. In the list, select **CPU (Tctl/Tdie)** and turn on **Report value in Gadget**.
5. Leave HWiNFO open. It can be minimized, and its own settings let it start with Windows.

The temperature shows up in a few seconds. The name has to be exactly `CPU (Tctl/Tdie)`, which is the one of AMD Ryzen processors.

### FPS, with RivaTuner

1. Install [RivaTuner Statistics Server](https://www.guru3d.com/download/rtss-rivatuner-statistics-server-download/) and leave it open. It can start with Windows.
2. Leave **Application detection level** in *Low* or higher. With *None*, it does not measure anything.
3. If you do not want its text over the game, set **Show On-Screen Display** to *Off*. Ludus still gets the FPS.

The FPS are shown only while you play a game that is in the drawer. Open RivaTuner before the game. Some games with anti-cheat do not let it measure.

### Something is missing?

| Missing | Check |
| --- | --- |
| CPU temperature | HWiNFO is open, reporting is on, and the sensor is `CPU (Tctl/Tdie)` |
| FPS | RivaTuner was open before the game, and the game is in the drawer |
| GPU | The card is AMD and its driver is installed |
| All the meters | They are turned on in **Settings**, **Meters** |

## Your data

Everything is in `%LOCALAPPDATA%\Ludus`: the database, the covers and the error log. The folders of your games are only read.

Ludus connects to the internet for three things: it sends the names of your games, or their numbers in Steam, to the public services of Steam to find their covers and their tags; it opens the links that you paste as a cover; and it asks GitHub, when it starts and once a day, whether there is a new version. It sends nothing about you or your games to GitHub, and it never downloads the new version: a dot on the bar tells you, and the menu of the bar opens its page. Turn it off in **Settings**, **General**, **Tell about new versions**.

The PIN stops curious eyes, not a determined person: the games are still visible in their stores and folders. If you forget it, `Ludus.exe --reset-pin` removes it, and the marked games stay hidden until you create a new one.

**To uninstall:** turn off **Start with Windows** in **Settings**, **General**, close the bar, and delete the program and `%LOCALAPPDATA%\Ludus`.

## Known limits

- No GPU data for NVIDIA or Intel, and no CPU temperature for Intel.
- Epic, GOG and Battle.net are not detected. Their games can be added as a folder or one by one.
- The hours are not counted for a game added with an address, a shortcut or the program of a store. One added with a browser or an emulator counts all the time that program is open.
- When an EA or Ubisoft game ends, a window that you opened yourself in the next 30 seconds may be closed once. This can be turned off in **Settings**, **General**, **Close the store on exit**.
- If a Steam library is created in one of your own folders, the folder becomes part of Steam and your other games in it leave the drawer.

## Build

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) on Windows.

```
dotnet test
dotnet publish src/Ludus.App -c Release --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```

| Project | Holds |
| --- | --- |
| `src/Ludus.Domain` | The rules, without Windows, database or screens |
| `src/Ludus.Data` | SQLite, the scanner of each store, the sensors and the search in Steam |
| `src/Ludus.App` | The WPF windows and their controllers |
| `tests/Ludus.Tests` | xUnit tests |

To translate Ludus, see [TRANSLATING.md](TRANSLATING.md).

To support another store, implement `IGameScanner` in `Ludus.Data`, add its platform in a new migration, and register the scanner in `App.xaml.cs`.

## Contact

Report a problem or an idea in [Issues](../../issues), or write to kagebattousai@outlook.com. If something failed, `%LOCALAPPDATA%\Ludus\app.log` helps; it may contain the names of your folders.

## Credits

Made in Ecuador 🇪🇨 by [chaosbattousai](https://github.com/chaosbattousai), with Claude, by Anthropic, as co-author.

[MIT license](LICENSE). The icons and libraries of others are in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). The covers and the names of the games and stores belong to their owners, who have no relation with this project.
