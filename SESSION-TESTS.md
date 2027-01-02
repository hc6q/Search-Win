# Search para Windows · Recursos e suspensão de abas

## Alpha 66 · Três ciclos de suspensão

[Execução no Windows](https://github.com/hc6q/Search-Win/actions/runs/53301785553) com WebView2 158.0.4370.61, quatro processadores lógicos e dez abas locais. Cada página contém um campo de texto, um vetor preenchido de 16 MiB e um temporizador de 200 ms. O teste força a suspensão por pressão de memória com uma meta de 1 MiB. Essa meta serve apenas para o teste.

| Ciclo | 10 acordadas | 9 suspensas | CPU com 10 acordadas | CPU com 9 suspensas | Retomar e conferir 10 abas |
| --- | ---: | ---: | ---: | ---: | ---: |
| 1 | 1.034 MiB | 427 MiB | 0,065% | 0,143% | 218 ms |
| 2 | 565 MiB | 373 MiB | 0,078% | 0,130% | 223 ms |
| 3 | 466 MiB | 260 MiB | 0,156% | 0,078% | 222 ms |

A memória residente caiu nos três ciclos. A CPU subiu em dois e caiu no terceiro. Em todas as retomadas, o teste confirmou os dez rascunhos e o primeiro byte de cada vetor. O temporizador da aba em primeiro plano avançou em cada intervalo de suspensão.

Cada medição de CPU cobre 30 segundos e soma o tempo de processador do Search e do WebView2, dividido pelo tempo decorrido e pelos quatro processadores lógicos. O teste identificou os mesmos 15 processos pelo PID e pela hora de início nas duas pontas de cada intervalo. Processos que começam e terminam entre leituras não entram na soma. A memória é a soma dos conjuntos residentes ao fim de cada intervalo e pode contar páginas compartilhadas mais de uma vez.

A carga é leve e sintética. Estes números não medem bateria, GPU, sites pesados nem vazamentos ao longo de horas. A duração das amostras e o temporizador diferem do ensaio da Alpha 36.

## Search para Windows · Alpha 36

Em **Settings → General → Resource controls → RAM target**, escolha a meta para o conjunto de processos. A cada verificação, o Search dá prioridade às abas há mais tempo em segundo plano. Quando a memória está acima da meta, aguarda 250 ms após cada suspensão bem-sucedida e mede de novo. Ao atingir a meta, só continua se houver abas que passaram do tempo de inatividade configurado.

## Teste de sessão

O teste abriu dez abas locais no Windows. Cada uma recebeu um rascunho diferente e um vetor preenchido de 16 MiB. Com o temporizador de inatividade desligado, duas leituras simuladas de 1.100 e 900 MiB para uma meta de 1.000 MiB verificaram a ordem e a parada após uma única suspensão.

Depois, o teste usou memória real e uma meta propositalmente inalcançável de 1 MiB para suspender nove abas. A primeira leitura de cada ciclo ocorreu após cinco segundos com as dez abas acordadas. A segunda ocorreu 30 segundos após a última suspensão. Na retomada, o teste conferiu o texto do formulário e o primeiro byte do vetor de cada aba.

| Ciclo | Dez acordadas | Nove suspensas | Tempo para selecionar e conferir as dez |
| --- | ---: | ---: | ---: |
| 1 | 1.038 MiB | 974 MiB | 166 ms |
| 2 | 997 MiB | 416 MiB | 159 ms |
| 3 | 556 MiB | 404 MiB | 166 ms |

## Como interpretar

O valor em MiB soma os conjuntos de trabalho do Search e dos processos do WebView2 e pode contar memória compartilhada mais de uma vez. O tempo inclui a comunicação com o JavaScript. Não mede o tempo de pintura de um quadro.

A comparação mostra o efeito de suspender abas neste cenário sintético. A versão anterior já suspendia abas. A mudança desta versão é parar mais cedo quando a memória volta à meta. Não houve comparação direta de desempenho entre versões. Três ciclos curtos não permitem concluir se há vazamentos após horas de uso, nem prever o consumo de sites reais.

[Laboratório de sessão](https://github.com/hc6q/Search-Win/actions/runs/52879285266) · [Testes de integração](https://github.com/hc6q/Search-Win/actions/runs/52879285270)
