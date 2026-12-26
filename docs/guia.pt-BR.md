# Guia do NumaDeck

[English](guide.md)

- [Tela de abertura](#tela-de-abertura)
- [Mapa](#mapa)
- [Painel de detalhes](#painel-de-detalhes)
- [Processos](#processos)
- [Regras](#regras)
- [Registro](#registro)
- [Ajustes](#ajustes)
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

Da esquerda para a direita: a RAM de cada processador, os processadores com seus núcleos, as placas de vídeo e os programas.

- **Cada quadro** de um processador é um núcleo físico, dividido nas suas duas threads. O preenchimento é o uso agora.
- **Cada faixa** liga um processador aos programas que rodaram nele. A largura é o trabalho medido, então um programa que usa os dois
  processadores aparece com duas faixas.
- **As linhas** entre um processador e uma placa são as lanes PCI Express em uso.
- **A barra do topo** resume NUMA, placa, núcleos, velocidade, plano de energia, regras e início com o Windows. Clique em um item para mudar.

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
| Uma placa de vídeo | Lanes e geração em uso, o que a placa e o slot aceitam, e a foto |
| Um programa | Memória, disco, rede, tarefas, serviços, linha de comando, e botões para criar regra ou encerrar |
| *Interrupções* | Os drivers que mais gastam CPU |
| Um driver | Para que serve, os aparelhos que ele atende, e um atalho para desativar ou trocar no Windows |

**Achar um driver que gasta CPU demais:** se um núcleo fica ocupado com o PC parado, clique nele. Os drivers aparecem em amarelo. Clique no de maior
porcentagem para ver os aparelhos dele. Se ele cuida de um controlador sem nada ligado, o NumaDeck sugere como testar a desativação.

**Timings da memória:** o Windows não informa os timings em uso. Se o CPU-Z estiver instalado, o NumaDeck pede um relatório a ele uma vez por
inicialização, sem jogo rodando. Sem ele, aparecem os valores gravados nos pentes ou os comuns para o código da peça.

**Foto da placa:** vem do Wikimedia Commons, pelo modelo, com autor e licença à mostra. *Outra foto* passa para a próxima, e *Usar a minha* ou *Colar*
usa a sua imagem.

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

## Ajustes

![Ajustes](images/settings.png)

**Onde ficam os jogos**

- **Placa de vídeo dos jogos:** os jogos vão para o processador em que ela está ligada.
- **Placa de vídeo do Windows e dos aplicativos:** só com duas ou mais placas diferentes. Usa a mesma preferência de *Configurações > Tela > Elementos
  gráficos* e vale na próxima vez que cada programa abrir.
- **Processador dos jogos:** seguir a placa, ou sempre o mesmo.
- **Núcleos usados:** todos, só a primeira thread de cada núcleo (*físicos*) ou só a segunda (*lógicos*). Alguns jogos rodam melhor sem dividir o
  núcleo; teste com os seus.
- **Plano de energia durante os jogos:** o automático escolhe um de alto desempenho. O anterior volta cerca de 20 segundos depois que o jogo fecha.

**Funcionamento**

- **Limitar o resto só enquanto houver jogo aberto:** fora dos jogos, os aplicativos usam os dois processadores.
- **Reconhecer jogos novos em tela cheia:** eles entram na sua lista.
- **Manter o dwm.exe na CPU da placa:** é o processo do Windows que monta a imagem da tela.

**Listas:** jogos, pastas de jogos e programas que nunca são tratados como jogo. A última vence as outras duas.

**Process Lasso:** se ele estiver instalado com regras de CPU, os dois programas disputariam. *Importar e desligar as regras* faz um backup das
configurações dele, traz os jogos para a sua lista e apaga só as regras de CPU. *Devolver as regras* desfaz.

**Idioma:** igual ao Windows, português ou inglês. Muda na próxima vez que o programa abrir.

## Pausar, bandeja e sair

- **Fechar a janela:** o NumaDeck continua funcionando ao lado do relógio.
- **Pausar:** tudo volta a usar os dois processadores, até você retomar.
- **Sair e desfazer tudo** (botão direito no ícone ao lado do relógio): fecha e desfaz processadores, prioridades, plano de energia e preferências de
  placa.

Depois de reiniciar o PC nada volta sozinho, a não ser que *Iniciar com o Windows* esteja ligado.

## Atualizações

Quando abre, o NumaDeck pergunta ao GitHub qual é a versão mais nova. Se houver uma, você vê o que mudou e escolhe *Atualizar agora*, *Agora não* ou *Pular
esta versão*. Aberto junto com o Windows, ele só mostra um aviso.

O arquivo só é aceito se vier do GitHub e se o SHA-256 conferir com o da versão publicada. O anterior fica guardado até a próxima abertura. Se algo
falhar, nada muda.

## Quando algo dá errado

Se acontecer um erro não tratado, o NumaDeck mostra um relato e oferece abrir uma issue no GitHub. O navegador abre com o texto preenchido, e nada é
publicado até você enviar por lá. Nome de usuário, nome do PC e pastas pessoais são retirados antes, mas leia, porque issues são públicas. Se o erro
fechou o programa, a oferta aparece na próxima abertura. As cópias ficam na pasta `crashes`.

## Arquivos

Tudo fica na pasta do programa.

| Arquivo | O que é |
| --- | --- |
| `settings.ini` | Suas opções, listas e regras. Edite só com o programa fechado |
| `logs`, `crashes`, `images` | Registro, relatos de erro e fotos das placas |
| `report.txt` | Retrato do PC, refeito a cada minuto |
| `original-power-plan.txt`, `original-gpu-preferences.txt` | O que devolver depois. Só existem enquanto algo está alterado |
| `process-lasso-backup.ini` | Cópia das configurações do Process Lasso |
| `cpu-z.txt` | Último relatório do CPU-Z |

`NumaDeck.exe /selftest` grava o `selftest.txt` com o que o programa leu dos seus processadores e placas.
