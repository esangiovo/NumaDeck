# Changelog

## 5.1.0

**Games on one processor, everything else on the other.** This is the first public download of NumaDeck, a Windows program for PCs with
two physical processors.

### What it does

- **Keeps games next to the graphics card.** It finds out which processor the card is attached to, runs the games there and moves everything
  else to the other one.
- **Shows a live map of the PC:** RAM, cores, PCI Express lanes, graphics cards and programs, linked by the measured load.
- **Tells what runs on each core,** down to the driver behind the interrupts.
- **Follows your rules** for each program: processor, priorities, usage limit, instances.
- **Undoes everything** when you pause or exit.

### How to install

Download `NumaDeck.exe` below, put it in a folder of its own and open it. It is not digitally signed yet, so Windows may show a warning.
From now on it offers new versions by itself, and asks before installing. The guide explains each feature:
[English](https://github.com/esangiovo/NumaDeck/blob/main/docs/guide.md),
[Português](https://github.com/esangiovo/NumaDeck/blob/main/docs/guia.pt-BR.md).

### Em português

Primeira versão pública do NumaDeck: mantém os jogos no processador em que a placa de vídeo está ligada e leva todo o resto para o outro.
Mostra um mapa ao vivo do PC, diz o que roda em cada núcleo, aceita regras por programa e desfaz tudo ao sair. Baixe o `NumaDeck.exe` abaixo,
coloque em uma pasta só dele e abra. Ele ainda não tem assinatura digital, então o Windows pode avisar. O programa abre no idioma do seu
Windows, em português ou inglês.

### Changes since 5.0.0

- Errors the program used to ignore are now written to the log file as `DETAIL`, once for each place.
- "No photo found" is remembered even if you change the language.
- Broken answers from GitHub or Wikimedia are refused instead of read halfway.
- Each release carries an attestation that proves GitHub built it from the public code.
- Large functions were split and there are more automated tests.

## 5.0.0

First public version. Before this it was a private tool called JogosCPU1.

- New name and new code structure, in English, with automated tests.
- Interface in English and Portuguese.
- Opening screen that shows each check while the program loads.
- Looks for new versions on GitHub and asks before updating.
- After a crash, offers to open a GitHub issue with a report free of personal data.
- Settings moved from `config.txt` to `settings.ini`.
