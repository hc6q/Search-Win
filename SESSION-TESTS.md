# Search para Windows · Alpha 36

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
