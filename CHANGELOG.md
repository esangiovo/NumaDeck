# Changelog

## 5.12.3

### Fixed

- **One PC froze completely with NumaDeck open.** The cause is still being investigated. The most likely one is reading the RAM temperature through the motherboard, so that reading is now off, and so are the ones of NVIDIA cards. You can turn them on in *Settings*, as readings in test.
- **Protection:** if the PC stops while NumaDeck is open, the temperatures that use the driver are turned off the next time, and the map tells you.
- The reading through the Nuvoton chip was removed.

The temperatures of the processor, of the disks and of AMD cards stay as they were, and so does the RAM of the Xeon processors that uses CPU-Z.

### Em português

- **Um PC travou por completo com o NumaDeck aberto.** A causa ainda está sendo investigada. A mais provável é a leitura da temperatura da RAM pela placa-mãe, então ela agora vem desligada, assim como as das placas NVIDIA. Dá para ligar nos *Ajustes*, como leituras em teste.
- **Proteção:** se o PC parar com o NumaDeck aberto, as temperaturas que usam o driver são desligadas na próxima vez, e o mapa avisa.
- A leitura pelo chip Nuvoton foi removida.

As temperaturas do processador, dos discos e das placas AMD continuam como estavam, e também a da RAM dos Xeons que usam o CPU-Z.

### Which file to download

`NumaDeck-Setup.exe` is the installer, the best choice for most people. `NumaDeck.exe` is the portable program. Neither is digitally signed yet, so Windows may show a warning.

## 5.12.2

### New

- **Temperatures on more PCs,** always through the same driver:
  - Video memory and hottest point of the NVIDIA cards that measure them.
  - AMD processors from before Ryzen, such as FX and Phenom II.
  - RAM on motherboards that use a Nuvoton chip to reach the modules.
  - RAM of more Xeon processors: E5 since the first generation, and Scalable from the 3rd to the 5th. Only on Xeon and Core i7 for X79 and X99, where the driver does not reach the sensors yet, this uses CPU-Z.
- **CPU-Z from the installer:** an option downloads and installs the official one. It is also in the details of the memory, for those who already have NumaDeck. It stays optional.

### Improved

- **Clicking a disk on the map opens its details,** like the other parts: activity, temperature, space, connection and who is using it. NVMe disks also show the life left, how much was written and the hours of use. The analysis of the space is one click away.
- With CPU-Z, the temperature of the RAM is read every five minutes instead of two, to use less of the processor.

### Em português

- **Temperaturas em mais PCs,** sempre pelo mesmo driver:
  - Memória de vídeo e ponto mais quente das placas NVIDIA que medem isso.
  - Processadores AMD anteriores ao Ryzen, como FX e Phenom II.
  - RAM em placas-mãe que usam um chip Nuvoton para chegar aos pentes.
  - RAM de mais processadores Xeon: E5 desde a primeira geração, e Scalable da 3ª à 5ª. Só em Xeon e Core i7 de X79 e X99, onde o driver ainda não alcança os sensores, isso usa o CPU-Z.
- **CPU-Z pelo instalador:** uma opção baixa e instala o oficial. Também está no painel da memória, para quem já tem o NumaDeck. Ele continua opcional.
- **Clicar em um disco no mapa abre os detalhes dele,** como nas outras peças: atividade, temperatura, espaço, ligação e quem está usando. Os NVMe mostram também a vida útil restante, quanto já foi gravado e as horas de uso. A análise do espaço fica a um clique.
- Com o CPU-Z, a temperatura da RAM é lida a cada cinco minutos em vez de dois, para usar menos o processador.

### Which file to download

`NumaDeck-Setup.exe` is the installer, the best choice for most people. `NumaDeck.exe` is the portable program. Neither is digitally signed yet, so Windows may show a warning.

## 5.12.1

### New

- **Temperature of the RAM on Xeon E5 v3 and v4 and Core i7-5000 and 6000 for X99,** module by module and next to its processor. No signed driver reaches those sensors, so NumaDeck reads them with CPU-Z, if it is installed, every two minutes while the window is open and no game is running.

### Improved

- **Much smoother map.** In a large window, each update of the map held the program for almost half a second. It now takes a small fraction of that, and moving the mouse over the map no longer gets stuck.
- **Offer to turn on the temperatures** on the map, for those who updated from inside the program: only the installer brings the driver.

### Fixed

- NVMe disks that do not answer the usual question of Windows had no temperature. It now comes from the health report that every NVMe keeps.

### Em português

- **Temperatura da RAM em Xeon E5 v3 e v4 e Core i7-5000 e 6000 de X99,** pente por pente e ao lado do seu processador. Nenhum driver assinado alcança esses sensores, então o NumaDeck lê com o CPU-Z, se ele estiver instalado, a cada dois minutos com a janela aberta e nenhum jogo rodando.
- **Mapa bem mais suave.** Em uma janela grande, cada atualização do mapa segurava o programa por quase meio segundo. Agora leva uma pequena fração disso, e passar o mouse pelo mapa não trava mais.
- **Oferta para ativar as temperaturas** no mapa, para quem atualizou por dentro do programa: só o instalador traz o driver.
- Os NVMe que não respondem à pergunta comum do Windows ficavam sem temperatura. Agora ela vem do relatório de saúde que todo NVMe guarda.

### Which file to download

`NumaDeck-Setup.exe` is the installer, the best choice for most people. `NumaDeck.exe` is the portable program. Neither is digitally signed yet, so Windows may show a warning.

## 5.12.0

### New

- **Temperatures on the map:** processors, RAM, graphics card and disks, in yellow when too hot.
- **Processor and RAM** need PawnIO, a free and signed driver that other monitoring programs also use. The installer offers it, and you can leave it out. If you update from inside NumaDeck or use the portable program, click a processor on the map and choose *Turn on the temperature*. Everything else works without it.
- **RAM** only appears when the modules have a sensor and the motherboard gives access to it.
- **Graphics card:** video memory, hottest point and fan too, on AMD cards. On other brands only the temperature of the chip is shown.

### Improved

- **Settings in three parts:** general, games and two processors. The last one only appears on PCs that have them.

### Em português

- **Temperaturas no mapa:** processadores, RAM, placa de vídeo e discos, em amarelo quando esquentam demais.
- **Processador e RAM** precisam do PawnIO, um driver gratuito e assinado que outros programas de monitoramento também usam. O instalador oferece, e você pode deixar de fora. Se você atualiza por dentro do NumaDeck ou usa o programa portátil, clique em um processador no mapa e escolha *Ativar temperatura*. Todo o resto funciona sem ele.
- **RAM** só aparece quando os pentes têm sensor e a placa-mãe dá acesso a ele.
- **Placa de vídeo:** também memória de vídeo, ponto mais quente e ventoinha, nas placas AMD. Em outras marcas aparece só a temperatura do chip.
- **Ajustes em três partes:** geral, jogos e dois processadores. A última só aparece em PCs que têm dois.

### Which file to download

`NumaDeck-Setup.exe` is the installer, the best choice for most people. `NumaDeck.exe` is the portable program. Neither is digitally signed yet, so Windows may show a warning.

## 5.10.0

### New

- **RAM of each program** in the list of the map, next to processor and graphics card.
- **Choose the order of the list:** click *CPU*, *RAM* or *GPU* to see first the programs that use the most. Your choice is remembered.

### Improved

- "100% on CPU0" looked like the processor was full. It now says "Runs only on CPU0".

### Em português

- **RAM de cada programa** na lista do mapa, ao lado de processador e placa de vídeo.
- **Escolha a ordem da lista:** clique em *CPU*, *RAM* ou *GPU* para ver primeiro os programas que mais usam. Sua escolha fica guardada.
- "100% na CPU0" parecia dizer que o processador estava cheio. Agora aparece "Roda só na CPU0".

### Which file to download

`NumaDeck-Setup.exe` is the installer, the best choice for most people. `NumaDeck.exe` is the portable program. Neither is digitally signed yet, so Windows may show a warning.

## 5.9.1

**The first official release of NumaDeck.** After a period of tests and improvements on real dual Xeon PCs, this version was chosen as the starting point of the project.

NumaDeck keeps games on one processor and everything else on the other, on PCs with two physical processors. It finds out which processor the graphics card is attached to, places each program and then measures where each one really ran.

### Games

- **Finds your games before you play:** Steam, Epic Games, GOG, Xbox, EA, Ubisoft, Battle.net, Riot Games, Rockstar Games and Amazon Games. You confirm which ones are games, and any other is recognized by its full-screen window.
- **Places each game** on the processor of the graphics card, and Windows and the apps on the other one.
- **Tells you when a game opens** and which processor it is on, next to the clock.
- **Power plan:** high performance during games, and the previous plan back afterwards.

### Live map of the PC

- RAM and memory channels, processors and their cores, PCI Express lanes, graphics cards, disks and programs, linked by the measured load.
- What runs on each core, down to the driver behind the interrupts.
- Which program is using each disk, with a warning when one gets in the way of the game.
- NUMA, TPM, Secure Boot and memory integrity at a glance.

### Tools

- **Rules per program:** processor, priorities, usage limit, number of instances, and what to do if it uses too much.
- **Memory:** how much RAM and graphics card memory each app uses.
- **Disk:** what takes up space, by folder, program and file. NumaDeck deletes nothing.
- **This PC:** motherboard, processors, memory modules, graphics card and Windows, in one page you can copy.

### Good to know

- In English and Portuguese, free and open source (GPL-3.0), with no telemetry. It updates itself, after asking.
- With one processor, more than two, or more than 64 logical processors, NumaDeck only observes and moves nothing.
- Windows 10 or 11, 64-bit. The [guide](https://github.com/esangiovo/NumaDeck/blob/main/docs/guide.md) explains each feature.

### Which file to download

`NumaDeck-Setup.exe` is the installer, the best choice for most people. `NumaDeck.exe` is the portable program. Neither is digitally signed yet, so Windows may show a warning.

---

### Em português

**A primeira versão oficial do NumaDeck.** Depois de um período de testes e melhorias em PCs reais com dois Xeon, esta versão foi escolhida como o ponto de partida do projeto.

O NumaDeck mantém os jogos em um processador e todo o resto no outro, em PCs com dois processadores físicos. Ele descobre em qual processador a placa de vídeo está ligada, coloca cada programa no lugar e depois mede onde cada um rodou de verdade.

#### Jogos

- **Acha seus jogos antes de você jogar:** Steam, Epic Games, GOG, Xbox, EA, Ubisoft, Battle.net, Riot Games, Rockstar Games e Amazon Games. Você confirma quais são jogos, e os outros são reconhecidos pela tela cheia.
- **Coloca cada jogo** no processador da placa de vídeo, e o Windows e os aplicativos no outro.
- **Avisa quando um jogo abre** e em qual processador ele está, perto do relógio.
- **Plano de energia:** alto desempenho durante os jogos, e o plano anterior de volta depois.

#### Mapa do PC ao vivo

- RAM e canais de memória, processadores e seus núcleos, lanes PCI Express, placas de vídeo, discos e programas, ligados pelo uso medido.
- O que roda em cada núcleo, até o driver por trás das interrupções.
- Qual programa está usando cada disco, com aviso quando um deles atrapalha o jogo.
- NUMA, TPM, Secure Boot e integridade da memória à vista.

#### Ferramentas

- **Regras por programa:** processador, prioridades, limite de uso, número de cópias e o que fazer se ele pesar demais.
- **Memória:** quanto cada aplicativo usa de RAM e de memória da placa de vídeo.
- **Disco:** o que ocupa espaço, por pasta, programa e arquivo. O NumaDeck não apaga nada.
- **Este PC:** placa-mãe, processadores, pentes de memória, placa de vídeo e Windows, em uma página que dá para copiar.

#### Bom saber

- Em português e inglês, gratuito e de código aberto (GPL-3.0), sem telemetria. Ele se atualiza sozinho, depois de perguntar.
- Com um processador, mais de dois, ou mais de 64 processadores lógicos, o NumaDeck só observa e não move nada.
- Windows 10 ou 11, 64 bits. O [guia](https://github.com/esangiovo/NumaDeck/blob/main/docs/guia.pt-BR.md) explica cada função.

#### Qual arquivo baixar

`NumaDeck-Setup.exe` é o instalador, a melhor escolha para a maioria. `NumaDeck.exe` é o programa portátil. Nenhum dos dois tem assinatura digital ainda, então o Windows pode mostrar um aviso.

## Test versions

The versions below came before the first official release and are no longer available to download. They stay here as the history of the project.

## 5.9.0

### New

- **Your games are found before you play.** NumaDeck looks for the games installed by Steam, Epic Games, GOG, Xbox, EA, Ubisoft, Battle.net, Riot
  Games, Rockstar Games and Amazon Games, and the ones that Windows remembers.
- **You confirm which ones are games.** A window lists what was found, now and whenever a new one is installed. It never asks while you play.
- **Notice when a game opens.** With the window closed, a message next to the clock says which processor the game went to, or that it could not be
  moved. It can be turned off in the settings.
- **Memory channels on the map:** the lines between the RAM and each processor now say how many channels are in use and how fast they are in
  theory, like the PCI Express lanes already did.

### Changed

- Full-screen recognition is now only for games that no store lists, and it also asks for your confirmation.

### Em português

- **Seus jogos são achados antes de você jogar.** O NumaDeck procura os jogos instalados pela Steam, Epic Games, GOG, Xbox, EA, Ubisoft,
  Battle.net, Riot Games, Rockstar Games e Amazon Games, e os que o Windows lembra.
- **Você confirma quais são jogos.** Uma janela lista o que foi achado, agora e sempre que um novo for instalado. Ela nunca aparece durante um
  jogo.
- **Aviso quando um jogo abre.** Com a janela fechada, uma mensagem perto do relógio diz para qual processador o jogo foi, ou que ele não pôde ser
  movido. Dá para desligar nos ajustes.
- **Canais da memória no mapa:** as linhas entre a RAM e cada processador agora dizem quantos canais estão em uso e a velocidade máxima deles na
  teoria, como as lanes PCI Express já faziam.
- O reconhecimento por tela cheia agora é só para jogos que nenhuma loja lista, e também pede sua confirmação.

### Which file to download

`NumaDeck-Setup.exe` is the installer, the best choice for most people. `NumaDeck.exe` is the portable program. Neither is digitally signed
yet, so Windows may show a warning.

## 5.8.1

### Improved

- **The map flows.** Instead of dots that moved in steps, streaks of light run inside the ribbons like a current, at the pace of your screen. The
  busier the ribbon, the faster and brighter. It still stops when the window is not in front, so it takes nothing from a game.

### Em português

- **O mapa flui.** No lugar dos pontinhos que andavam aos trancos, fios de luz correm dentro das faixas como uma corrente, no ritmo da sua tela.
  Quanto mais uso, mais rápidos e brilhantes. Continua parando quando a janela não está na frente, então não tira nada de um jogo.

### Which file to download

`NumaDeck-Setup.exe` is the installer, the best choice for most people. `NumaDeck.exe` is the portable program. Neither is digitally signed
yet, so Windows may show a warning.

## 5.8.0

### New

- **Who is using each disk.** On the map, ribbons link the disks to the programs that are reading or writing now. The faster, the wider.
- **The disk of each program,** in its details: where it is installed, how much it is reading and writing, how busy the disk is, how long it
  takes to answer, and who else is using it.
- **Warning during games:** when the disk of the game stays busy because of another program, the map and the log say which one. It can be
  turned off in the settings.

Windows itself does the measuring; nothing else needs to be installed.

### Em português

- **Quem está usando cada disco.** No mapa, faixas ligam os discos aos programas que estão lendo ou gravando agora. Quanto mais rápido, mais
  largas.
- **O disco de cada programa,** nos detalhes dele: onde está instalado, quanto está lendo e gravando, quanto o disco está ocupado, quanto demora
  para responder, e quem mais está usando.
- **Aviso durante os jogos:** quando o disco do jogo fica ocupado por causa de outro programa, o mapa e o registro dizem qual. Dá para desligar
  nos ajustes.

Quem mede é o próprio Windows; não precisa instalar mais nada.

### Which file to download

`NumaDeck-Setup.exe` is the installer, the best choice for most people. `NumaDeck.exe` is the portable program. Neither is digitally signed
yet, so Windows may show a warning.

## 5.7.1

- **Several graphics cards and disks on the same processor:** the map now makes the cards and disks more compact instead of leaving some out.
  Before, a disk could disappear from the map on PCs with two graphics cards, or in a small window.

### Em português

- **Várias placas de vídeo e discos no mesmo processador:** o mapa agora deixa as placas e os discos mais compactos, em vez de tirar alguns. Antes,
  um disco podia sumir do mapa em PCs com duas placas de vídeo, ou em uma janela pequena.

### Which file to download

`NumaDeck-Setup.exe` is the installer, the best choice for most people. `NumaDeck.exe` is the portable program. Neither is digitally signed
yet, so Windows may show a warning.

## 5.7.0

### New

- **Disks on the map.** Each NVMe SSD appears next to its processor, linked by the lanes it uses. The SATA and USB disks appear inside the
  chipset, which hangs from the first processor by a link of its own. Disks on a controller card stay together in it. Each one shows its
  drives, the space in use and how much it is reading and writing now. Click one to see what takes up its space.
- **RAM in frames,** one for each processor, or a single one when NUMA is off.
- The disks and where they are attached are also in the report.

### Em português

- **Discos no mapa.** Cada SSD NVMe aparece ao lado do seu processador, ligado pelas lanes que usa. Os discos SATA e USB ficam dentro do chipset,
  que é ligado ao primeiro processador por um caminho próprio. Os discos de uma placa controladora ficam juntos nela. Cada um mostra as
  unidades, o espaço usado e quanto está lendo e gravando agora. Clique em um para ver o que ocupa o espaço dele.
- **RAM em molduras,** uma para cada processador, ou uma só quando o NUMA está desligado.
- Os discos e onde estão ligados também entram no relatório.

### Which file to download

`NumaDeck-Setup.exe` is the installer, the best choice for most people. `NumaDeck.exe` is the portable program. Neither is digitally signed
yet, so Windows may show a warning.

## 5.6.0

NumaDeck now recognizes **more kinds of PC** without depending on the names each maker chose.

- **Memory:** the processor of each slot comes from the way the BIOS groups the slots, and only then from their names. It was checked with the
  names used by Dell, HP, Supermicro, Intel, Gigabyte, Asus and generic boards. If the BIOS gives no clue, NumaDeck estimates from the order of
  the slots and says so.
- **Graphics card with NUMA off:** its processor comes from the PCI Express buses the board really has, instead of a fixed number.
- **Processors:** knows the code names from the first Core 2 and Xeon 5500 to the current ones. Others work the same, shown by family and model.
- **DDR to DDR5,** including modules faster than the original BIOS field allows.

### Em português

O NumaDeck agora reconhece **mais tipos de PC**, sem depender dos nomes que cada fabricante escolheu.

- **Memória:** a CPU de cada slot vem de como a BIOS agrupa os slots, e só depois dos nomes. Foi conferido com os nomes usados por Dell, HP,
  Supermicro, Intel, Gigabyte, Asus e placas genéricas. Se a BIOS não der pista, ele estima pela ordem dos slots e avisa.
- **Placa de vídeo com o NUMA desligado:** a CPU dela vem dos barramentos PCI Express que a placa-mãe tem de verdade, e não de um número fixo.
- **Processadores:** conhece os codinomes desde os primeiros Core 2 e Xeon 5500 até os atuais. Os outros funcionam igual, mostrados por família
  e modelo.
- **De DDR a DDR5,** incluindo pentes mais rápidos do que o campo original da BIOS permite.

### Which file to download

`NumaDeck-Setup.exe` is the installer, the best choice for most people. `NumaDeck.exe` is the portable program. Neither is digitally signed
yet, so Windows may show a warning.

## 5.5.1

- **RAM with NUMA off:** the map keeps the slots next to each processor, inside a single frame, instead of a loose block with curved lines.
- **Missing memory:** warns when Windows sees much less RAM than the modules add up to, as with memory mirroring.

### Em português

- **RAM com o NUMA desligado:** o mapa mantém os pentes ao lado de cada processador, em uma moldura só, no lugar do bloco solto com linhas curvas.
- **Memória faltando:** avisa quando o Windows enxerga bem menos RAM do que os pentes somam, como no espelhamento de memória.

### Which file to download

`NumaDeck-Setup.exe` is the installer, the best choice for most people. `NumaDeck.exe` is the portable program. Neither is digitally signed
yet, so Windows may show a warning.

## 5.5.0

- **TPM, Secure Boot and HVCI on the map:** the band at the top shows which ones are on. Point at it for details, or click it to open the About
  page.

### Em português

- **TPM, Secure Boot e HVCI no mapa:** a faixa do topo mostra quais estão ativos. Passe o mouse para ver os detalhes, ou clique para abrir a
  página Sobre.

### Which file to download

`NumaDeck-Setup.exe` is the installer, the best choice for most people. `NumaDeck.exe` is the portable program. Neither is digitally signed
yet, so Windows may show a warning.

## 5.4.0

### New

- **This PC,** on the About page, now describes the whole machine: operating system and build, UEFI, Secure Boot, TPM, memory integrity (HVCI),
  GPU scheduling (HAGS), motherboard, chipset, BIOS, processors, memory modules, graphics card with its driver, and disks. One click copies it.
- **Processor features** (AVX2, BMI2, AES-NI and others), there and in the details of each processor on the map. The ones it does not have are
  dimmed.
- **The model of the disk** appears under each drive on the Disk page.

### Changed

- **The search for card photos is gone.** The map now shows the load of the card as a ring, with the icon of the driver's program (AMD Software,
  NVIDIA App or Intel Graphics) inside it. NumaDeck only goes online to look for new versions. If you have an `images` folder in the program's
  folder, you can delete it.

All of the PC data comes from Windows and from the BIOS. It needs no other program and installs no driver. Serial numbers are never shown.

### Em português

- **Este PC,** na página Sobre, agora descreve a máquina inteira: sistema e compilação, UEFI, Secure Boot, TPM, integridade da memória (HVCI),
  agendamento da GPU (HAGS), placa-mãe, chipset, BIOS, processadores, módulos de memória, placa de vídeo com o driver e discos. Um clique
  copia tudo.
- **Recursos do processador** (AVX2, BMI2, AES-NI e outros), ali e nos detalhes de cada processador no mapa. Os que ele não tem ficam apagados.
- **O modelo do disco** aparece em cada unidade, na página Disco.

- **A busca de foto da placa saiu.** O mapa agora mostra o uso da placa em um anel, com o ícone do programa do driver (AMD Software, NVIDIA App
  ou Intel Graphics) dentro. O NumaDeck só acessa a internet para procurar versões novas. Se existir uma pasta `images` na pasta do programa,
  pode apagar.

Os dados do PC vêm do Windows e da BIOS, sem outro programa e sem instalar driver. Números de série nunca aparecem.

### Which file to download

`NumaDeck-Setup.exe` is the installer, the best choice for most people. `NumaDeck.exe` is the portable program. Neither is digitally signed
yet, so Windows may show a warning.

## 5.3.0

### New

- **About page:** the version, updates, help and license, and a summary of your PC that you can copy into a problem report.
- **The version is always in sight,** at the bottom of the menu. When there is a new one, the text turns green and says so. Click it to open
  the About page.

If you answer *Not now* to an update, NumaDeck keeps the notice in the menu instead of forgetting it until the next start.

### Em português

- **Página Sobre:** versão, atualizações, ajuda e licença, e um resumo do seu PC que dá para copiar em um relato de problema.
- **A versão fica sempre visível,** no rodapé do menu. Quando sai uma nova, o texto fica verde e avisa. Clique nele para abrir a página Sobre.
- Se você responder *Agora não* a uma atualização, o aviso continua no menu.

### Which file to download

`NumaDeck-Setup.exe` is the installer, the best choice for most people. `NumaDeck.exe` is the portable program. Neither is digitally signed
yet, so Windows may show a warning.

## 5.2.0

NumaDeck now also shows **where the memory and the disk space go**, and comes with an **installer**.

### New

- **Memory page:** how much RAM, graphics card memory and card time each app uses, with its processes added up. From there you can open the
  app's details or end it.
- **Disk page,** with four tabs:
  - **Folders:** a map and a list of what takes up space, one folder at a time.
  - **Programs:** what is installed and the size measured in each folder, not just what the installer declared.
  - **Largest files:** the 200 largest files of the drive, by type.
  - **Cleanup:** how much is piled up in the Recycle Bin, temporary files, Windows Update, shader and browser caches and old downloads.
- **Hibernation:** turn it off, reduce it by half or turn it back on. On PCs with a lot of RAM its file takes tens of GB.
- **Installer** (`NumaDeck-Setup.exe`), in English and Portuguese, with a Start menu shortcut and an uninstaller.

NumaDeck deletes no files. It measures, explains and opens the right place in Windows; the only change it makes to the disk is hibernation,
and it asks first.

### Which file to download

- `NumaDeck-Setup.exe`: the installer, the best choice for most people.
- `NumaDeck.exe`: the portable program, to run from any folder.

Already have NumaDeck? It offers this version by itself when it opens. The program is not digitally signed yet, so Windows may show a
warning.

### Em português

O NumaDeck agora também mostra **para onde vão a memória e o espaço em disco**, e ganhou um **instalador**.

- **Memória:** quanto cada aplicativo usa de RAM, de memória da placa e de tempo da placa.
- **Disco:** mapa das pastas, tamanho real de cada programa, maiores arquivos e o que dá para limpar.
- **Hibernação:** desligar, reduzir pela metade ou religar. Em PCs com muita RAM, o arquivo dela ocupa dezenas de GB.
- **Instalador:** `NumaDeck-Setup.exe`, em português e inglês. O `NumaDeck.exe` continua como versão portátil.

O NumaDeck não apaga arquivos: ele mede, explica e abre o lugar certo do Windows. Quem já usa recebe o aviso da versão nova ao abrir.

### Under the hood

- Before each release, the build machine opens every page, reads a whole drive, and installs and uninstalls the program for real.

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
