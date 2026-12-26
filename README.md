<img src="docs/images/logo.png" width="72" align="right" alt="">

# NumaDeck

**Games on one processor, everything else on the other.** NumaDeck is a Windows program for PCs with two physical processors, such as
gaming builds with dual Xeon boards.

[Português](README.pt-BR.md) · [Guide](docs/guide.md) · [Download](../../releases/latest)

![The map: RAM, processors, graphics card and programs, linked by the measured load](docs/images/map.png)

## Why

On a dual-processor board, each processor has its own RAM and its own PCI Express slots. A game that wanders between the two, or that
runs on the processor far from the graphics card, waits on the link between them. NumaDeck finds out which processor the graphics card
is attached to, keeps the games there and moves everything else to the other one.

It then checks the result: it asks Windows where each process is allowed to run and measures where each one actually ran.

## What it does

- Recognizes games by Steam, Epic, GOG and Xbox folders, by your own list and by full-screen windows.
- Shows a live map of the PC: RAM, cores, PCI Express lanes, graphics cards and programs.
- Tells what is running on each core, down to the driver behind the interrupts.
- Sets rules per program: processor, priorities, usage limit, instances, and what to do if it uses too much.
- Changes the power plan during games and puts the previous one back afterwards.
- Undoes everything when you pause or exit.

The [guide](docs/guide.md) explains each feature.

With **one processor**, NumaDeck only observes: the map, the measurements and the power plan work, and no process is moved. The same goes
for PCs with more than two processors or more than 64 logical processors.

## Install

1. Download `NumaDeck.exe` from the [latest release](../../releases/latest) and put it in a folder of its own.
2. Open it. Windows asks for administrator rights, needed to change the processor of other programs.
3. For the best result, enable NUMA in the BIOS (on many boards the option is called *NUMA* or *Memory Interleaving*).

The program is not digitally signed yet, so Windows SmartScreen or your antivirus may warn about it. You can check the file against
`NumaDeck.exe.sha256` in the release, confirm that GitHub built it from this code with `gh attestation verify NumaDeck.exe --repo
esangiovo/NumaDeck`, or [build it yourself](CONTRIBUTING.md).

To remove it, turn off *Start with Windows*, choose *Exit and undo everything* in the tray icon and delete the folder.

### Requirements

- Windows 10 or 11, 64-bit. .NET Framework 4.8 is already part of Windows 11 and of current Windows 10 versions.
- Optional: [CPU-Z](https://www.cpuid.com/softwares/cpu-z.html), only to show the memory timings in use.

## Online games

NumaDeck does not read or change the memory of games. It uses the same Windows functions as Task Manager to choose cores and priority.
Some anti-cheats block even that; NumaDeck then says so and leaves the game alone. There is no guarantee about how each anti-cheat reacts.

## Privacy

NumaDeck has no telemetry. It goes online only to:

- ask GitHub for the latest version when it opens, and download it if you agree;
- look for a photo of your graphics card model on Wikimedia Commons.

Both can be turned off in Settings. Crash reports are never sent by the program: it opens a filled-in GitHub issue in your browser, and you
decide whether to post it.

## License

[GPL-3.0](LICENSE). NumaDeck comes with no warranty.
