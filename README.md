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

- Finds the games installed on the PC before you play, from ten stores, and asks you to confirm. Any other is recognized by its full-screen window.
- Tells you, next to the clock, when a game opens and which processor it is on.
- Shows a live map of the PC: RAM, cores, PCI Express lanes, graphics cards, disks and programs, with load and temperature.
- Shows which program is using each disk, and warns when one gets in the way of the game.
- Tells what is running on each core, down to the driver behind the interrupts.
- Sets rules per program: processor, priorities, usage limit, instances, and what to do if it uses too much.
- Shows how much RAM and graphics card memory each app uses.
- Shows what takes up space on your drives: folders, programs, largest files and leftovers. It deletes nothing, and can turn hibernation off or
  reduce it, which frees tens of GB on PCs with a lot of RAM.
- Changes the power plan during games and puts the previous one back afterwards.
- Undoes the changes to processors and power when you pause or exit.

The [guide](docs/guide.md) explains each feature.

With **one processor**, NumaDeck only observes: the map, the measurements, the memory and disk pages and the power plan work, and no process is moved. The same goes
for PCs with more than two processors or more than 64 logical processors.

![The Disk page: a map of the folders and their sizes](docs/images/disk.png)

## Install

1. Download `NumaDeck-Setup.exe` from the [latest release](../../releases/latest) and run it.
2. Open NumaDeck from the Start menu. Windows asks for administrator rights, needed to change the processor of other programs.
3. For the best result, enable NUMA in the BIOS (on many boards the option is called *NUMA* or *Memory Interleaving*).

Prefer not to install? `NumaDeck.exe`, in the same release, is the portable program: put it in a folder of its own and open it. Both update
themselves, after asking.

The program is not digitally signed yet, so Windows SmartScreen or your antivirus may warn about it. You can check each file against
its `.sha256` in the release, confirm that GitHub built it from this code with `gh attestation verify NumaDeck-Setup.exe --repo
esangiovo/NumaDeck`, or [build it yourself](CONTRIBUTING.md).

To remove it, choose *Exit and undo everything* in the tray icon and uninstall NumaDeck in the Windows settings. If you use the portable
program, turn off *Start with Windows* before exiting and delete the folder.

### Requirements

- Windows 10 or 11, 64-bit. .NET Framework 4.8 is already part of Windows 11 and of current Windows 10 versions.
- Optional: [CPU-Z](https://www.cpuid.com/softwares/cpu-z.html): shows the memory timings in use and, on Xeon processors, the temperature of the RAM. The installer can download it.

## Online games

NumaDeck does not read or change the memory of games. It uses the same Windows functions as Task Manager to choose cores and priority.
Some anti-cheats block even that; NumaDeck then says so and leaves the game alone. There is no guarantee about how each anti-cheat reacts.

## Privacy

NumaDeck has no telemetry. It goes online only to ask GitHub for the latest version when it opens, and to download it if you agree. This can
be turned off in Settings.

What it reads from your drives and programs stays on your PC.

Crash reports are never sent by the program: it opens a filled-in GitHub issue in your browser, and you
decide whether to post it.

## License

[GPL-3.0](LICENSE). NumaDeck comes with no warranty. It carries parts of [other projects](THIRD-PARTY.md).
