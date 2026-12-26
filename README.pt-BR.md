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

- Reconhece jogos pelas pastas da Steam, Epic, GOG e Xbox, pela sua lista e por janelas em tela cheia.
- Mostra um mapa ao vivo do PC: RAM, núcleos, lanes PCI Express, placas de vídeo e programas.
- Diz o que está rodando em cada núcleo, até o driver por trás das interrupções.
- Cria regras por programa: processador, prioridades, limite de uso, número de cópias e o que fazer se ele pesar demais.
- Troca o plano de energia durante os jogos e devolve o anterior depois.
- Desfaz tudo quando você pausa ou sai.

O [guia](docs/guia.pt-BR.md) explica cada função.

Com **um processador**, o NumaDeck só observa: o mapa, as medições e o plano de energia funcionam, e nenhum processo é movido. O mesmo vale
para PCs com mais de dois processadores ou mais de 64 processadores lógicos.

## Instalar

1. Baixe o `NumaDeck.exe` da [versão mais nova](../../releases/latest) e coloque em uma pasta só dele.
2. Abra. O Windows pede permissão de administrador, necessária para mudar o processador de outros programas.
3. Para o melhor resultado, ligue o NUMA na BIOS (em muitas placas a opção se chama *NUMA* ou *Memory Interleaving*).

O programa ainda não tem assinatura digital, então o SmartScreen do Windows ou o antivírus podem avisar. Você pode conferir o arquivo com o
`NumaDeck.exe.sha256` da versão, confirmar que o GitHub o compilou a partir deste código com `gh attestation verify NumaDeck.exe --repo
esangiovo/NumaDeck`, ou [compilar você mesmo](CONTRIBUTING.md).

Para remover, desligue *Iniciar com o Windows*, escolha *Sair e desfazer tudo* no ícone ao lado do relógio e apague a pasta.

### Requisitos

- Windows 10 ou 11, de 64 bits. O .NET Framework 4.8 já vem no Windows 11 e nas versões atuais do Windows 10.
- Opcional: [CPU-Z](https://www.cpuid.com/softwares/cpu-z.html), só para mostrar os timings da memória em uso.

## Jogos online

O NumaDeck não lê nem altera a memória dos jogos. Ele usa as mesmas funções do Windows que o Gerenciador de Tarefas usa para escolher núcleos
e prioridade. Alguns anti-cheats bloqueiam até isso; nesse caso o NumaDeck avisa e deixa o jogo em paz. Não há garantia de como cada
anti-cheat reage.

## Privacidade

O NumaDeck não coleta dados de uso. Ele só acessa a internet para:

- perguntar ao GitHub qual é a versão mais nova quando abre, e baixar se você aceitar;
- procurar uma foto do modelo da sua placa de vídeo no Wikimedia Commons.

Os dois podem ser desligados em Ajustes. O programa nunca envia relatos de erro sozinho: ele abre uma issue do GitHub já preenchida no seu
navegador, e você decide se publica.

## Licença

[GPL-3.0](LICENSE). O NumaDeck não tem garantia.
