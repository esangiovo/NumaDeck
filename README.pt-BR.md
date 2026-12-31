<img src="docs/images/logo.png" width="72" align="right" alt="">

# NumaDeck

**Jogos em um processador, todo o resto no outro.** O NumaDeck é um programa de Windows para PCs com dois processadores físicos, como os
montados para jogos com placas de Xeon duplo.

[English](README.md) · [Guia](docs/guia.pt-BR.md) · [Baixar](../../releases/latest)

![O mapa: RAM, processadores, placa de vídeo e programas, ligados pelo uso medido](docs/images/map.png)

## Por quê

Em uma placa-mãe com dois processadores, cada um tem a própria RAM e os próprios slots PCI Express. Um jogo que fica pulando entre os dois,
ou que roda no processador longe da placa de vídeo, perde tempo na ligação entre eles. O NumaDeck descobre em qual processador a placa de
vídeo está ligada, mantém os jogos nele e leva todo o resto para o outro.

Depois ele confere: pergunta ao Windows onde cada processo pode rodar e mede onde cada um rodou de verdade.

## O que ele faz

- Acha os jogos instalados no PC antes de você jogar, de dez lojas, e pede sua confirmação. Os outros são reconhecidos pela tela cheia.
- Avisa, perto do relógio, quando um jogo abre e em qual processador ele está.
- Mostra um mapa ao vivo do PC: RAM, núcleos, lanes PCI Express, placas de vídeo, discos e programas, com uso e temperatura.
- Mostra qual programa está usando cada disco, e avisa quando um deles atrapalha o jogo.
- Diz o que está rodando em cada núcleo, até o driver por trás das interrupções.
- Cria regras por programa: processador, prioridades, limite de uso, número de cópias e o que fazer se ele pesar demais.
- Mostra quanto cada aplicativo usa de RAM e de memória da placa de vídeo.
- Mostra o que ocupa espaço nos discos: pastas, programas, maiores arquivos e sobras. Ele não apaga nada, e pode desligar ou reduzir a
  hibernação, o que libera dezenas de GB em PCs com muita RAM.
- Troca o plano de energia durante os jogos e devolve o anterior depois.
- Desfaz as mudanças de processador e energia quando você pausa ou sai.

O [guia](docs/guia.pt-BR.md) explica cada função.

Com **um processador**, o NumaDeck só observa: o mapa, as medições, as páginas de memória e disco e o plano de energia funcionam, e nenhum processo é movido. O mesmo vale
para PCs com mais de dois processadores ou mais de 64 processadores lógicos.

![A página Disco: um mapa das pastas e seus tamanhos](docs/images/disk.png)

## Instalar

1. Baixe o `NumaDeck-Setup.exe` da [versão mais nova](../../releases/latest) e execute.
2. Abra o NumaDeck pelo menu Iniciar. O Windows pede permissão de administrador, necessária para mudar o processador de outros programas.
3. Para o melhor resultado, ligue o NUMA na BIOS (em muitas placas a opção se chama *NUMA* ou *Memory Interleaving*).

Prefere não instalar? O `NumaDeck.exe`, na mesma versão, é o programa portátil: coloque em uma pasta só dele e abra. Os dois se atualizam
sozinhos, depois de perguntar.

O programa ainda não tem assinatura digital, então o SmartScreen do Windows ou o antivírus podem avisar. Você pode conferir cada arquivo com o
`.sha256` dele na versão, confirmar que o GitHub o compilou a partir deste código com `gh attestation verify NumaDeck-Setup.exe --repo
esangiovo/NumaDeck`, ou [compilar você mesmo](CONTRIBUTING.md).

Para remover, escolha *Sair e desfazer tudo* no ícone ao lado do relógio e desinstale o NumaDeck nas configurações do Windows. Se usar o
portátil, desligue *Iniciar com o Windows* antes de sair e apague a pasta.

### Requisitos

- Windows 10 ou 11, de 64 bits. O .NET Framework 4.8 já vem no Windows 11 e nas versões atuais do Windows 10.
- Opcional: [CPU-Z](https://www.cpuid.com/softwares/cpu-z.html): mostra os timings da memória em uso e, em processadores Xeon, a temperatura da RAM. O instalador pode baixar.

## Jogos online

O NumaDeck não lê nem altera a memória dos jogos. Ele usa as mesmas funções do Windows que o Gerenciador de Tarefas usa para escolher núcleos
e prioridade. Alguns anti-cheats bloqueiam até isso; nesse caso o NumaDeck avisa e deixa o jogo em paz. Não há garantia de como cada
anti-cheat reage.

## Privacidade

O NumaDeck não coleta dados de uso. Ele só acessa a internet para perguntar ao GitHub qual é a versão mais nova quando abre, e para baixar se
você aceitar. Dá para desligar isso em Ajustes.

O que ele lê dos seus discos e programas fica no seu PC.

O programa nunca envia relatos de erro sozinho: ele abre uma issue do GitHub já preenchida no seu
navegador, e você decide se publica.

## Licença

[GPL-3.0](LICENSE). O NumaDeck não tem garantia. Ele leva partes de [outros projetos](THIRD-PARTY.md).
