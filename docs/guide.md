# NumaDeck guide

[Português](guia.pt-BR.md)

- [Opening screen](#opening-screen)
- [Map](#map)
- [Details panel](#details-panel)
- [Processes](#processes)
- [Memory](#memory)
- [Disk](#disk)
- [Rules](#rules)
- [Log](#log)
- [Games](#games)
- [Settings](#settings)
- [About](#about)
- [Pause, tray and exit](#pause-tray-and-exit)
- [Updates](#updates)
- [When something goes wrong](#when-something-goes-wrong)
- [Files](#files)

## Opening screen

![Opening screen with six checks](images/opening.png)

While it loads, NumaDeck shows what it found: processors, memory, graphics cards, your settings, how the last session ended and whether
there is a new version. Yellow means it needs attention, such as NUMA off in the BIOS. Started with Windows, it goes straight to the tray,
without this screen.

## Map

![Map](images/map.png)

From left to right: the RAM of each processor, the processors with their cores, the disks and graphics cards, and the programs.

- **Each square** in a processor is a physical core, split into its two threads. The fill is the current load.
- **Each ribbon** links a processor to the programs that ran on it. Its width is the measured work, so a program that uses both processors
  shows up with two ribbons.
- **The purple ribbons** link a disk to the programs that are reading from it or writing to it now, from 1 MB/s. The faster, the wider.
- **The lines** between a processor and a card or NVMe SSD are the PCI Express lanes in use.
- **The lines** between the RAM and a processor are the memory channels: how many are in use and, in theory, how fast they are together.
- **Chipset:** the SATA and USB disks do not talk to a processor directly. They go through the chipset, which is attached to CPU0. In a small
  window it shows only how many disks it has. Click a disk to see its details.
- **The band at the top** sums up NUMA, the Windows protections (TPM, Secure Boot and HVCI, green when on), card, cores, speed, power plan,
  rules and start with Windows. Click an item to change it. A narrow window hides the last ones.

**Temperatures:** the graphics card and the disks show theirs, as Windows gives them, and turn yellow when too hot. On AMD cards the driver also
gives the video memory and the hottest point of the chip. Most USB disks
do not say, and a resting hard disk is not asked, so that it does not wake up.

The processors and the RAM need [PawnIO](https://pawnio.eu), a free and signed driver, because Windows does not let programs read them. The
installer of NumaDeck offers it. If you updated from inside the program, the map offers it once. To install it later, click a processor on the map and choose
*Turn on the temperature*. For the RAM, NumaDeck
shows the hottest module, and only when the modules have a sensor (all DDR5 and part of the DDR4) and the motherboard gives access to it: many
boards for Xeon do not. NumaDeck only reads the sensors. To stop, turn it off in *Settings*. PawnIO stays when you uninstall NumaDeck, since
other programs may use it: remove it in the Windows settings, under Apps. Do the same if the anti-cheat of a game complains about the driver.

| Part | Where the temperature appears |
| --- | --- |
| Processor | Intel since 2008 and AMD since Phenom. With two AMD EPYC, only the first one |
| Graphics card | All, from Windows. Video memory and hottest point: AMD from its driver; NVIDIA in test, off by default |
| Disks | NVMe and SATA. Most USB ones do not say |
| RAM | In test, off by default: all DDR5, and DDR4 and DDR3 with a sensor. Common DDR4 for games has none, so no program can show it |
| RAM of Xeon E5, Xeon Scalable from the 3rd generation and Core i7 for X79 and X99 | With CPU-Z installed, every five minutes while the window is open and no game is running. PawnIO has no module for these yet |

**Readings in test** may freeze some PCs, and only turn on in *Settings*. If the PC stops while NumaDeck is open, even in a power cut, the
temperatures that use the driver are turned off the next time. The file `logs\sensors.txt` says what was being read.

**When another program disturbs the game:** if the disk of an open game stays busy and another program is behind a good part of it, the disk
shows *Contended by* in yellow, and the log says who it is and how fast. It matters most on hard disks and SATA SSDs. You can turn it off in the
settings.

**The list of programs** shows how much of the processor, RAM and graphics card each one uses. Click *CPU*, *RAM* or *GPU* at the top of the list to
see first the ones that use the most; click again to go back to the automatic order, which joins processor, card and disk. Under each name is
where it runs: *Runs only on CPU0* means that none of its work left that processor, not that it is using all of it.

Rest the mouse on anything to see an explanation, and click to open its details. Right-click a program to mark it as a game, say it is not
one, or create a rule.

**Measure where each one runs** measures for 5 seconds. With the window in front, NumaDeck also measures 1 second in every 10 by itself.

> With NUMA off in the BIOS, the RAM is interleaved between the processors and appears as a single block.

## Details panel

![Details of a processor](images/cpu.png)

| Click on | To see |
| --- | --- |
| A core | Which processes, threads and drivers ran on it, and its load over the last minutes |
| The name of a processor | Load, real speed, PCI Express lanes, model, cache and top users |
| RAM | Channels, speed, timings and each module |
| A graphics card | Driver, lanes and generation in use, and what the card and the slot support |
| A disk | Activity, temperature, space, connection and who is using it. NVMe also shows the life left, how much was written and the hours of use |
| A program | The disk where it is installed, how much it uses it and who else does, memory, network, threads, services, command line, and buttons to create a rule or end it |
| *Interrupts* | The drivers that use the most CPU |
| A driver | What it does, the devices it serves, and a shortcut to disable or change it in Windows |

**Finding a driver that uses too much CPU:** if a core stays busy with the PC idle, click it. Drivers appear in yellow. Click the one with the
highest percentage to see its devices. If it runs a controller with nothing connected, NumaDeck suggests how to test disabling it.

**Memory timings:** Windows does not report the timings in use. If CPU-Z is installed, NumaDeck asks it for a report once per boot, with no game
running. Without it, you see the values stored in the modules or usual for their part number.

**Card icon:** the ring shows the load. Inside it is the icon of the driver's program (AMD Software, NVIDIA App or Intel Graphics), read from your
PC. Without that program, the name of the maker appears.

## Processes

The full list, with where each process may run, whether that was confirmed with Windows, and where it ran in the last measurement.

| Status | Meaning |
| --- | --- |
| Confirmed | Windows confirms it is on the right processor |
| Compiling | Game engine compiling shaders, allowed on both processors until the game appears |
| Misplaced | It should be on one processor but is not; NumaDeck corrects it |
| Contested | Another program keeps changing it back, so NumaDeck stopped insisting |
| Blocked or Protected | Windows or an anti-cheat does not allow the change |

**Save report** writes `report.txt`, useful to attach to an issue. It lists your open programs, so read it before publishing.

## Memory

![Memory](images/memory.png)

How much RAM, graphics card memory and card time each app uses, read again every few seconds while the page is open.

- **RAM** counts only what belongs to the app, as Task Manager does. On Windows 10 it also includes libraries shared with other programs, so it
  is a little higher.
- **Card memory** is what the app keeps on the graphics card. **RAM lent to the card** is what did not fit there, or was left in RAM by choice.
- **Add up the processes of each app** joins, for example, the dozens of processes of a browser. Turn it off to see them one by one.

Click a column title to sort. Double click opens the app's details. **End app** closes all of its processes, after asking: unsaved work is lost.

## Disk

![Disk](images/disk.png)

Choose a drive on the left and click *Analyze*, or choose a single folder. Reading a whole drive takes from seconds to a few minutes. The
result is kept until you close NumaDeck; *Read again* updates it.

NumaDeck **deletes nothing** here. It measures, explains and opens the right place in Windows. The only thing it changes is hibernation.

- **Folders:** the larger the block, the more space it takes. Double click opens a folder, and the path above the map goes back. System files
  such as `pagefile.sys` come with an explanation.
- **Programs:** what is installed, with the size measured in the program's folder. The sign ~ marks a size declared by the installer, used when
  it did not say where the program is. *Uninstall* opens the program's own uninstaller.
- **Largest files:** the 200 largest files of the drive, with a filter by type. With a type chosen, a folder with
  hundreds of large files may not have all of them considered.
- **Cleanup:** how much is piled up in the usual places and whether each one is safe to clear. *Windows Disk Cleanup* and *Storage Sense* are
  the Windows tools that do the cleaning.

**Hibernation** writes the RAM to `hiberfil.sys` when the PC hibernates, and Windows reserves about 40% of the RAM for that file: around
100 GB on a PC with 256 GB. Three buttons, in *Folders* and in *Cleanup*, change it after asking:

| Button | Effect |
| --- | --- |
| Turn off hibernation | Frees all of the space. The *Hibernate* option and Fast Startup are lost |
| Reduce by half | The file drops to about 20% of the RAM. Fast Startup stays, *Hibernate* is lost |
| Turn on again | Back to the Windows default |

Files that exist only in the cloud, such as OneDrive files not downloaded, take no space and are not counted. Neither are folder shortcuts
(junctions), so nothing is counted twice.

## Rules

![Rules](images/rules.png)

A rule holds for one program every time it opens. You can set:

- **Where it runs:** automatic, one processor, or both.
- **Usage limit:** up to 75, 50, 25 or 10% of the processor. It works by giving the program fewer cores.
- **Priorities** for processor, disk and memory, and Windows' **efficiency mode**.
- **Open and close:** close it whenever it opens, reopen it if it closes, or limit the number of instances. Programs closed this way are not asked
  to save. After 4 closings in 5 minutes, NumaDeck stops reopening.
- **Watch:** if it goes above a CPU or RAM limit for some time, log it, lower its priority for 5 minutes, close it or restart it.

For every program:

- **Automatic balance:** when apps use 60% or more of their processor, background programs using 8% or more get a lower priority until things
  calm down. The program in front is never touched.
- **Keep the PC and the screen awake** while a game is open.
- **Balanced plan when idle:** switches the power plan after some time without keyboard or mouse.

Windows core processes cannot have rules.

## Log

What NumaDeck did and when: games found, processes moved, power plan changes, warnings and errors. *Also show every ordinary program that opened*
includes the rest. The files are kept for 14 days.

## Games

![Games found, waiting for confirmation](images/games.png)

NumaDeck looks for installed games when it opens and every 5 minutes, and asks you to confirm the new ones. It never asks while a game is open.
What you uncheck is treated as an ordinary program. Both answers can be changed in the settings.

| Where | What it reads |
| --- | --- |
| Steam, Epic Games, Riot Games | The file that the store writes for each installed game |
| GOG, Ubisoft, Rockstar Games | The list of games in the Windows registry |
| EA, Battle.net, Amazon Games | The list of programs installed on Windows |
| Xbox | The folder of the Xbox app on each disk |
| Windows | The games that the Game Bar remembers. They start unchecked, because it sometimes remembers other programs |

Until you answer, the ones from the stores are already treated as games. No file outside these places is searched, and nothing leaves the PC.

## Settings

![Settings](images/settings.png)

**General**

- **Start with Windows** and **look for a new version when opening.**
- **Language:** same as Windows, Portuguese or English. It changes the next time the program opens.
- **Read the temperature of the processor:** needs the PawnIO driver, see [Map](#map). It also covers the disks that only answer directly.
- **Readings in test:** see [Map](#map).
- **Measure 1 s in every 10 while this window is in front:** keeps the map showing where each program really runs.
- **Read the timings with CPU-Z when the PC starts:** only if CPU-Z is on the PC.

**Games**

- **Graphics card for games:** with two processors, games go to the one this card is attached to.
- **Graphics card for Windows and apps:** only with two or more different cards. It uses the same preference as *Settings > Display > Graphics* and applies
  the next time each program opens.
- **Power plan during games:** automatic picks a high performance plan. The previous one comes back about 20 seconds after the game closes.
- **Look for the games installed on this PC:** see [Games](#games).
- **Recognize the other games by full screen:** for those that no store lists. After about 10 seconds in front, filling the screen and using the
  graphics card, a program is treated as a game, and you confirm it when you finish playing.
- **With the window closed, tell when a game opens:** a notice next to the clock says which processor the game is on, or that it could not be
  moved.
- **Warn when another program slows the game's disk.**

**Two processors:** only appears on a PC that has them.

- **Processor for games:** follow the card, or always the same one.
- **Cores used:** all, only the first thread of each core (*physical*) or only the second (*logical*). Some games run better without sharing cores;
  test with yours.
- **Limit everything else only while a game is open:** outside games, apps use both processors.
- **Keep dwm.exe on the card's CPU:** it is the Windows process that composes the screen image.

**Lists:** games, game folders and programs never treated as games. The last one beats the other two. *Find games* searches right away.

**Other programs that pin processors:** if one of them, such as Process Lasso, has rules for the same games, the two would fight. NumaDeck notices,
stops correcting that program and writes it in the log. Leave the rules in only one of them.

## About

![About](images/about.png)

The version, whether it is the installed or the portable program, updates, help and license.

**This PC** describes the machine, using only Windows and the BIOS:

- **Operating system:** edition, build, how it starts (UEFI or legacy BIOS), Secure Boot, TPM, memory integrity (HVCI) and GPU scheduling
  (HAGS). Some online games only open with TPM 2.0 and Secure Boot. Memory integrity protects Windows and can cost some performance in games.
- **Motherboard, processors, memory, graphics card and disks.** The chipset comes from the names of its devices, so it is missing if its
  drivers are not installed.
- **Processor features:** Windows confirms the first group one by one, and the ones the processor does not have are dimmed. The second group
  is common to the whole processor family; Windows does not confirm it, and the BIOS may have turned something off.

**Copy** puts all of it in the clipboard, ready for a problem report, without your user name, PC name or serial numbers.

The version is also at the bottom of the menu, on every page. When there is a new one, that text turns green; click it to open this page.

## Pause, tray and exit

- **Close the window:** NumaDeck keeps working next to the clock.
- **Pause:** everything may use both processors again, until you resume.
- **Exit and undo everything** (right-click the tray icon): closes and undoes processors, priorities, power plan and card preferences.

After a restart nothing comes back by itself, unless *Start with Windows* is on.

## Updates

When it opens, NumaDeck asks GitHub for the latest version. If there is one, you see what changed and choose *Update now*, *Not now* or *Skip this
version*. Started in the tray, it only shows a notice. After *Not now*, the notice stays in the menu; *See and update*, on the
About page, opens it again. *Check now* looks at any time.

The download is accepted only from GitHub and only if its SHA-256 matches the one in the release. The previous file is kept until the next
start. If anything fails, nothing changes.

## When something goes wrong

If an error is not handled, NumaDeck shows a report and offers to open a GitHub issue. The browser opens with the text filled in; nothing is
published until you submit it there. User name, PC name and personal folders are removed first, but read it, because issues are public. If the
crash closed the program, the offer appears the next time it opens. Copies stay in the `crashes` folder.

## Files

Everything stays in the program's folder: `C:\Program Files\NumaDeck` if you used the installer. To bring your settings from the portable
program to the installed one, copy `settings.ini` with NumaDeck closed.

| File | What it is |
| --- | --- |
| `settings.ini` | Your settings, lists and rules. Edit only with the program closed |
| `logs`, `crashes` | Log and crash reports |
| `report.txt` | Snapshot of the PC, rewritten every minute |
| `original-power-plan.txt`, `original-gpu-preferences.txt` | What to restore. Exist only while something is changed |
| `process-lasso-backup.ini` | Copy of the Process Lasso settings, made by versions before 5.9.1 |
| `cpu-z.txt` | Last CPU-Z report |
| `cpu-z` | Copy of the CPU-Z you installed, with settings of its own, to read the memory sensors |

`NumaDeck.exe /selftest` writes `selftest.txt` with how the program reads your processors and cards.
