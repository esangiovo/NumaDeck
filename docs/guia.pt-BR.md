# Guia do NumaDeck

[English](guide.md)

- [Tela de abertura](#tela-de-abertura)
- [Mapa](#mapa)
- [Painel de detalhes](#painel-de-detalhes)
- [Processos](#processos)
- [Memória](#memória)
- [Disco](#disco)
- [Regras](#regras)
- [Registro](#registro)
- [Jogos](#jogos)
- [Ajustes](#ajustes)
- [Sobre](#sobre)
- [Pausar, bandeja e sair](#pausar-bandeja-e-sair)
- [Atualizações](#atualizações)
- [Quando algo dá errado](#quando-algo-dá-errado)
- [Arquivos](#arquivos)

As imagens mostram o programa em inglês; os textos em português seguem a mesma ordem.

## Tela de abertura

![Tela de abertura com seis verificações](images/opening.png)

Enquanto carrega, o NumaDeck mostra o que encontrou: processadores, memória, placas de vídeo, suas opções, como terminou a última sessão e se
há versão nova. Amarelo pede atenção, como o NUMA desligado na BIOS. Aberto junto com o Windows, ele vai direto para o lado do relógio, sem
esta tela.

## Mapa

![Mapa](images/map.png)

Da esquerda para a direita: a RAM de cada processador, os processadores com seus núcleos, os discos e placas de vídeo, e os programas.

- **Cada quadro** de um processador é um núcleo físico, dividido nas suas duas threads. O preenchimento é o uso agora.
- **Cada faixa** liga um processador aos programas que rodaram nele. A largura é o trabalho medido, então um programa que usa os dois
  processadores aparece com duas faixas.
- **As faixas roxas** ligam um disco aos programas que estão lendo ou gravando nele agora, a partir de 1 MB/s. Quanto mais rápido, mais largas.
- **As linhas** entre um processador e uma placa ou SSD NVMe são as lanes PCI Express em uso.
- **As linhas** entre a RAM e um processador são os canais da memória: quantos estão em uso e, na teoria, a velocidade deles juntos.
- **Chipset:** os discos SATA e USB não falam direto com um processador. Eles passam pelo chipset, que é ligado à CPU0. Em uma janela pequena
  ele mostra só quantos discos tem. Clique em um disco para ver os detalhes dele.
- **A barra do topo** resume NUMA, as proteções do Windows (TPM, Secure Boot e HVCI, em verde quando ativos), placa, núcleos, velocidade,
  plano de energia, regras e início com o Windows. Clique em um item para mudar. Em uma janela estreita, os últimos somem.

**Temperaturas:** a placa de vídeo e os discos mostram a deles, como o Windows informa, e ficam em amarelo quando esquentam demais. Nas placas
AMD, o driver informa também a memória de vídeo e o ponto mais quente do chip. A maioria dos discos USB não informa, e um HD em repouso não é consultado, para não ser acordado.

Os processadores e a RAM precisam do [PawnIO](https://pawnio.eu), um driver gratuito e assinado, porque o Windows não deixa os programas lerem a
temperatura deles. O instalador do NumaDeck oferece. Se você atualizou por dentro do programa, o mapa oferece uma vez. Para instalar depois, clique em um
processador no mapa e escolha *Ativar temperatura*. Na RAM,
o NumaDeck mostra o pente mais quente, e só quando os pentes têm sensor (todos os DDR5 e parte dos DDR4) e a placa-mãe dá acesso a ele: muitas placas
para Xeon não dão. O NumaDeck só lê os sensores. Para parar, desligue nos *Ajustes*. O PawnIO continua no PC quando você desinstala o NumaDeck, já que
outros programas podem usá-lo: remova nas configurações do Windows, em Aplicativos. Faça o mesmo se o anti-cheat de um jogo reclamar do driver.

| Peça | Onde a temperatura aparece |
| --- | --- |
| Processador | Intel desde 2008 e AMD desde o Phenom. Com dois AMD EPYC, só o primeiro |
| Placa de vídeo | Todas, pelo Windows. Memória de vídeo e ponto mais quente: AMD pelo driver dela; NVIDIA em teste, desligada por padrão |
| Discos | NVMe e SATA. A maioria dos USB não informa |
| RAM | Em teste, desligada por padrão: todos os DDR5, e DDR4 e DDR3 com sensor. O DDR4 comum de jogos não tem, então nenhum programa consegue mostrar |
| RAM de Xeon E5, Xeon Scalable a partir da 3ª geração e Core i7 de X79 e X99 | Com o CPU-Z instalado, a cada cinco minutos com a janela aberta e nenhum jogo rodando. O PawnIO ainda não tem um módulo para eles |

**As leituras em teste** podem travar alguns PCs, e só ligam pelos *Ajustes*. Se o PC parar com o NumaDeck aberto, mesmo por falta de luz, as
temperaturas que usam o driver são desligadas na próxima vez. O arquivo `logs\sensors.txt` diz o que estava sendo lido.

**Quando outro programa atrapalha o jogo:** se o disco de um jogo aberto fica ocupado e outro programa responde por boa parte disso, o disco mostra
*Disputa com* em amarelo, e o registro diz quem é e a que velocidade. Pesa mais em HDs e SSDs SATA. Dá para desligar nos ajustes.

**A lista de programas** mostra quanto cada um usa do processador, da RAM e da placa de vídeo. Clique em *CPU*, *RAM* ou *GPU* no topo da lista para
ver primeiro os que mais usam; clique de novo para voltar à ordem automática, que junta processador, placa e disco. Embaixo de cada nome está
onde ele roda: *Roda só na CPU0* quer dizer que nada dele saiu daquele processador, não que ele está usando o processador todo.

Pare o mouse sobre qualquer coisa para ver a explicação e clique para abrir os detalhes. Clique com o botão direito em um programa para marcar
como jogo, dizer que não é, ou criar uma regra.

**Medir onde cada um roda** mede por 5 segundos. Com a janela na frente, o NumaDeck também mede sozinho 1 segundo a cada 10.

> Com o NUMA desligado na BIOS, a RAM fica misturada entre os processadores e aparece como um bloco só.

## Painel de detalhes

![Detalhes de um processador](images/cpu.png)

| Clique em | Para ver |
| --- | --- |
| Um núcleo | Quais processos, tarefas e drivers rodaram nele, e o uso nos últimos minutos |
| O nome de um processador | Uso, velocidade real, lanes PCI Express, modelo, cache e quem mais usa |
| RAM | Canais, frequência, timings e cada pente |
| Uma placa de vídeo | Driver, lanes e geração em uso, e o que a placa e o slot aceitam |
| Um disco | Atividade, temperatura, espaço, ligação e quem está usando. Os NVMe mostram também a vida útil restante, quanto já foi gravado e as horas de uso |
| Um programa | O disco onde está instalado, quanto ele usa e quem mais usa, memória, rede, tarefas, serviços, linha de comando, e botões para criar regra ou encerrar |
| *Interrupções* | Os drivers que mais gastam CPU |
| Um driver | Para que serve, os aparelhos que ele atende, e um atalho para desativar ou trocar no Windows |

**Achar um driver que gasta CPU demais:** se um núcleo fica ocupado com o PC parado, clique nele. Os drivers aparecem em amarelo. Clique no de maior
porcentagem para ver os aparelhos dele. Se ele cuida de um controlador sem nada ligado, o NumaDeck sugere como testar a desativação.

**Timings da memória:** o Windows não informa os timings em uso. Se o CPU-Z estiver instalado, o NumaDeck pede um relatório a ele uma vez por
inicialização, sem jogo rodando. Sem ele, aparecem os valores gravados nos pentes ou os comuns para o código da peça.

**Ícone da placa:** o anel mostra o uso. Dentro dele fica o ícone do programa do driver (AMD Software, NVIDIA App ou Intel Graphics), lido do seu
PC. Sem esse programa, aparece o nome do fabricante.

## Processos

A lista completa, com onde cada processo pode rodar, se isso foi confirmado com o Windows e onde ele rodou na última medição.

| Situação | O que significa |
| --- | --- |
| Confirmado | O Windows confirma que está no processador certo |
| Compilando | Motor de jogo compilando shaders, liberado nos dois processadores até o jogo aparecer |
| Fora do lugar | Deveria estar em um processador e não está; o NumaDeck corrige |
| Em disputa | Outro programa fica mudando de volta, então o NumaDeck parou de insistir |
| Bloqueado ou Protegido | O Windows ou um anti-cheat não permite a mudança |

**Salvar relatório** grava o `report.txt`, útil para anexar em uma issue. Ele lista os programas abertos, então leia antes de publicar.

## Memória

![Memória](images/memory.png)

Quanto cada aplicativo usa de RAM, de memória da placa de vídeo e de tempo da placa, lido de novo a cada poucos segundos enquanto a página está
aberta.

- **RAM** conta só o que é do aplicativo, como o Gerenciador de Tarefas. No Windows 10 inclui também bibliotecas divididas com outros programas,
  então fica um pouco maior.
- **Memória da placa** é o que o aplicativo mantém na placa de vídeo. **RAM emprestada à placa** é o que não coube nela, ou ficou na RAM por escolha.
- **Somar os processos de cada aplicativo** junta, por exemplo, as dezenas de processos de um navegador. Desligue para ver um por um.

Clique no título de uma coluna para ordenar. Duplo clique abre os detalhes do aplicativo. **Encerrar aplicativo** fecha todos os processos dele,
depois de perguntar: o que não foi salvo se perde.

## Disco

![Disco](images/disk.png)

Escolha uma unidade à esquerda e clique em *Analisar*, ou escolha uma pasta só. Ler uma unidade inteira leva de segundos a alguns minutos. O
resultado fica guardado até você fechar o NumaDeck; *Ler de novo* atualiza.

O NumaDeck **não apaga nada** aqui. Ele mede, explica e abre o lugar certo do Windows. A única coisa que ele muda é a hibernação.

- **Pastas:** quanto maior o bloco, mais espaço ele ocupa. Duplo clique entra na pasta, e o caminho acima do mapa volta. Arquivos do sistema,
  como o `pagefile.sys`, vêm com uma explicação.
- **Programas:** o que está instalado, com o tamanho medido na pasta do programa. O sinal ~ marca um tamanho declarado pelo instalador, usado
  quando ele não disse onde o programa está. *Desinstalar* abre o desinstalador do próprio programa.
- **Maiores arquivos:** os 200 maiores arquivos da unidade, com filtro por tipo. Com um tipo escolhido, uma pasta
  com centenas de arquivos grandes pode não ter todos na conta.
- **Limpeza:** quanto está acumulado nos lugares de sempre e se é seguro limpar cada um. *Limpeza de Disco do Windows* e *Sensor de
  Armazenamento* são as ferramentas do Windows que fazem a limpeza.

A **hibernação** grava a RAM no `hiberfil.sys` quando o PC hiberna, e o Windows reserva cerca de 40% da RAM para esse arquivo: uns 100 GB em um
PC com 256 GB. Três botões, em *Pastas* e em *Limpeza*, mudam isso depois de perguntar:

| Botão | Efeito |
| --- | --- |
| Desativar hibernação | Libera todo o espaço. A opção *Hibernar* e a Inicialização Rápida deixam de existir |
| Reduzir pela metade | O arquivo cai para cerca de 20% da RAM. A Inicialização Rápida continua, *Hibernar* some |
| Reativar | Volta ao padrão do Windows |

Arquivos que só existem na nuvem, como os do OneDrive não baixados, não ocupam espaço e não são contados. Atalhos de pasta (junções) também não,
então nada é contado duas vezes.

## Regras

![Regras](images/rules.png)

Uma regra vale para um programa toda vez que ele abre. Dá para escolher:

- **Onde roda:** automático, um processador, ou os dois.
- **Limite de uso:** até 75, 50, 25 ou 10% do processador. Funciona dando menos núcleos ao programa.
- **Prioridades** no processador, no disco e na memória, e o **modo eficiência** do Windows.
- **Abrir e fechar:** fechar sempre que abrir, reabrir se fechar, ou limitar o número de cópias. Programas fechados assim não perguntam se quer
  salvar. Depois de fechar 4 vezes em 5 minutos, o NumaDeck para de reabrir.
- **Vigiar:** se passar de um limite de CPU ou RAM por algum tempo, registrar, baixar a prioridade por 5 minutos, fechar ou reiniciar.

Para todos os programas:

- **Equilíbrio automático:** quando os aplicativos usam 60% ou mais do processador deles, programas em segundo plano que usam 8% ou mais ficam com
  prioridade menor até acalmar. O programa que está na frente nunca é mexido.
- **Não deixar o PC nem a tela dormir** com jogo aberto.
- **Plano Equilibrado com o PC parado:** troca o plano de energia depois de um tempo sem teclado e mouse.

Processos do núcleo do Windows não podem ter regra.

## Registro

O que o NumaDeck fez e quando: jogos encontrados, processos movidos, trocas de plano de energia, avisos e erros. *Mostrar também cada programa comum
que abriu* inclui o resto. Os arquivos ficam guardados por 14 dias.

## Jogos

![Jogos encontrados, esperando confirmação](images/games.png)

O NumaDeck procura os jogos instalados quando abre e a cada 5 minutos, e pede que você confirme os novos. Ele nunca pergunta com um jogo aberto.
O que você desmarcar é tratado como programa comum. As duas respostas podem ser mudadas nos ajustes.

| Onde | O que ele lê |
| --- | --- |
| Steam, Epic Games, Riot Games | O arquivo que a loja grava para cada jogo instalado |
| GOG, Ubisoft, Rockstar Games | A lista de jogos no registro do Windows |
| EA, Battle.net, Amazon Games | A lista de programas instalados no Windows |
| Xbox | A pasta do aplicativo Xbox em cada disco |
| Windows | Os jogos que a Game Bar lembra. Começam desmarcados, porque às vezes ela lembra de outros programas |

Até você responder, os das lojas já são tratados como jogos. Nenhum arquivo fora desses lugares é vasculhado, e nada sai do PC.

## Ajustes

![Ajustes](images/settings.png)

**Geral**

- **Iniciar com o Windows** e **procurar versão nova ao abrir.**
- **Idioma:** igual ao Windows, português ou inglês. Muda na próxima vez que o programa abrir.
- **Ler a temperatura do processador:** precisa do driver PawnIO, veja [Mapa](#mapa). Vale também para os discos que só respondem direto.
- **Leituras em teste:** veja [Mapa](#mapa).
- **Medir sozinho, 1 s a cada 10, com esta janela na frente:** mantém o mapa mostrando onde cada programa roda de verdade.
- **Ler os timings com o CPU-Z quando o PC liga:** só se o CPU-Z estiver no PC.

**Jogos**

- **Placa de vídeo dos jogos:** com dois processadores, os jogos vão para aquele em que ela está ligada.
- **Placa de vídeo do Windows e dos aplicativos:** só com duas ou mais placas diferentes. Usa a mesma preferência de *Configurações > Tela > Elementos
  gráficos* e vale na próxima vez que cada programa abrir.
- **Plano de energia durante os jogos:** o automático escolhe um de alto desempenho. O anterior volta cerca de 20 segundos depois que o jogo fecha.
- **Procurar os jogos instalados neste PC:** veja [Jogos](#jogos).
- **Reconhecer os outros jogos pela tela cheia:** para os que nenhuma loja lista. Depois de uns 10 segundos na frente, ocupando a tela e usando a
  placa de vídeo, o programa é tratado como jogo, e você confirma quando terminar de jogar.
- **Com a janela fechada, avisar quando um jogo abrir:** um aviso perto do relógio diz em qual processador o jogo está, ou que ele não pôde ser
  movido.
- **Avisar quando outro programa ocupar o disco do jogo.**

**Dois processadores:** só aparece em um PC que tenha dois.

- **Processador dos jogos:** seguir a placa, ou sempre o mesmo.
- **Núcleos usados:** todos, só a primeira thread de cada núcleo (*físicos*) ou só a segunda (*lógicos*). Alguns jogos rodam melhor sem dividir o
  núcleo; teste com os seus.
- **Limitar o resto só enquanto houver jogo aberto:** fora dos jogos, os aplicativos usam os dois processadores.
- **Manter o dwm.exe na CPU da placa:** é o processo do Windows que monta a imagem da tela.

**Listas:** jogos, pastas de jogos e programas que nunca são tratados como jogo. A última vence as outras duas. *Procurar jogos* busca na
hora.

**Outros programas que prendem processadores:** se um deles, como o Process Lasso, tiver regras para os mesmos jogos, os dois disputariam. O NumaDeck
percebe, para de corrigir esse programa e anota no registro. Deixe as regras em só um deles.

## Sobre

![Sobre](images/about.png)

A versão, se é o programa instalado ou o portátil, atualizações, ajuda e licença.

**Este PC** descreve a máquina, usando só o Windows e a BIOS:

- **Sistema operacional:** edição, compilação, como ele inicia (UEFI ou BIOS antiga), Secure Boot, TPM, integridade da memória (HVCI) e
  agendamento da GPU (HAGS). Alguns jogos online só abrem com TPM 2.0 e Secure Boot. A integridade da memória protege o Windows e pode custar
  um pouco de desempenho nos jogos.
- **Placa-mãe, processadores, memória, placa de vídeo e discos.** O chipset vem do nome dos dispositivos dele, então não aparece se os drivers
  não estiverem instalados.
- **Recursos do processador:** o Windows confirma o primeiro grupo um a um, e os que o processador não tem ficam apagados. O segundo grupo é
  comum a toda a família; o Windows não confirma, e a BIOS pode ter desligado algum.

**Copiar** põe tudo na área de transferência, pronto para um relato de problema, sem o seu nome de usuário, o nome do PC ou números de série.

A versão também fica no rodapé do menu, em todas as páginas. Quando sai uma nova, esse texto fica verde; clique nele para abrir esta página.

## Pausar, bandeja e sair

- **Fechar a janela:** o NumaDeck continua funcionando ao lado do relógio.
- **Pausar:** tudo volta a usar os dois processadores, até você retomar.
- **Sair e desfazer tudo** (botão direito no ícone ao lado do relógio): fecha e desfaz processadores, prioridades, plano de energia e preferências de
  placa.

Depois de reiniciar o PC nada volta sozinho, a não ser que *Iniciar com o Windows* esteja ligado.

## Atualizações

Quando abre, o NumaDeck pergunta ao GitHub qual é a versão mais nova. Se houver uma, você vê o que mudou e escolhe *Atualizar agora*, *Agora não* ou *Pular
esta versão*. Aberto junto com o Windows, ele só mostra um aviso. Depois de *Agora não*, o aviso fica no menu; *Ver e
atualizar*, na página Sobre, abre de novo. *Procurar agora* procura a qualquer momento.

O arquivo só é aceito se vier do GitHub e se o SHA-256 conferir com o da versão publicada. O anterior fica guardado até a próxima abertura. Se algo
falhar, nada muda.

## Quando algo dá errado

Se acontecer um erro não tratado, o NumaDeck mostra um relato e oferece abrir uma issue no GitHub. O navegador abre com o texto preenchido, e nada é
publicado até você enviar por lá. Nome de usuário, nome do PC e pastas pessoais são retirados antes, mas leia, porque issues são públicas. Se o erro
fechou o programa, a oferta aparece na próxima abertura. As cópias ficam na pasta `crashes`.

## Arquivos

Tudo fica na pasta do programa: `C:\Program Files\NumaDeck` se você usou o instalador. Para levar os seus ajustes do portátil para o
instalado, copie o `settings.ini` com o NumaDeck fechado.

| Arquivo | O que é |
| --- | --- |
| `settings.ini` | Suas opções, listas e regras. Edite só com o programa fechado |
| `logs`, `crashes` | Registro e relatos de erro |
| `report.txt` | Retrato do PC, refeito a cada minuto |
| `original-power-plan.txt`, `original-gpu-preferences.txt` | O que devolver depois. Só existem enquanto algo está alterado |
| `process-lasso-backup.ini` | Cópia das configurações do Process Lasso, feita por versões antes da 5.9.1 |
| `cpu-z.txt` | Último relatório do CPU-Z |
| `cpu-z` | Cópia do CPU-Z que você instalou, com ajustes próprios, para ler os sensores da memória |

`NumaDeck.exe /selftest` grava o `selftest.txt` com o que o programa leu dos seus processadores e placas.
