# Search para Windows · Casos de borda da Alpha 58

A bateria usa a implementação do Search em Windows Forms e WebView2, com perfil de teste, servidor HTTP em loopback e dados sintéticos. A suíte de modelo também roda no Linux com .NET 8. Uma verificação pode cobrir várias entradas. A contagem da suíte inclui testes anteriores do projeto e não representa a quantidade de itens desta lista.

## Falhas reproduzidas

1. Sem protocolo, a entrada fictícia `name:dummy@example.test` se tornava uma URL de pesquisa. A versão corrigida recusa esse formato antes de construir a consulta. O teste só examinou a string produzida. Não há evidência de envio de dados reais. Uma URL válida com `@` no caminho continua funcionando.
2. [Um loop de respostas 302](https://github.com/hc6q/Search-Win/actions/runs/53196612263) terminava com `ConnectionAborted` e sem mensagem. O Search passou a mostrar o erro de redirecionamento no limite observado e quando o motor informa `RedirectFailed`. O reconhecimento do limite usa a contagem de redirecionamentos e o endereço final. Outros runtimes podem reportar o erro de forma diferente.
3. [O primeiro teste de 204](https://github.com/hc6q/Search-Win/actions/runs/53196311916) esperava o status 204 no evento de conclusão. O motor informou um cancelamento. A asserção agora confirma a requisição no servidor, a preservação do endereço anterior, o fim do carregamento e a ausência de painel de erro.

## Cobertura por prioridade

| Área | Exercitado | Ainda em aberto ou parcial |
|---|---|---|
| P0 · 1. Endereço | Entrada vazia, espaços, HTTPS incompleto, localhost, IPv6, porta, credenciais, tamanhos de 2.049 e 65.537 caracteres no caminho, mil parâmetros, fragmentos, controles, espaços, %, %ZZ, IDN, punycode, domínio de alfabetos mistos, esquemas, barras, ../, ponto final e caixa | A função de resolução manteve o domínio de alfabetos mistos em Unicode. Isso não comprova proteção contra homógrafos. Sem protocolo, porta inválida, tel, mailto e esquema personalizado podem virar pesquisas. A rejeição de javascript digitado não cobre links nem todos os redirecionamentos. O teste de tamanho chama a função diretamente, sem simular colagem na UI. |
| P0 · 2. Navegação | 302 com voltar e avançar, pushState, replaceState, hash, 204, 404, POST e voltar, loop, conexão recusada e nova tentativa, callbacks de login | Reenvio após POST, bfcache comprovado, retenção completa do histórico, downloads por link, política completa de popups e janelas |
| P0 · 3. Abas | Fechar e reabrir pelo comando Ctrl+Shift+T, pins, reordenação, mute, alternância, suspensão, maximização, F11 e vídeo. Faixa com 50, 100 e 500 abas adicionais sob demanda | Não foram carregados 500 sites simultâneos. Faltam duplicação sob carga, timers, indicador sonoro e várias janelas em monitores físicos. |
| P0 · 6. Segurança | CSP com script inline e controle, origem isolada do iframe, isolamento privado, permitir, negar e revogar câmera, microfone, localização, notificações e leitura da área de transferência no perfil descartável | As permissões usam a API do perfil para uma origem fictícia. Sem dispositivo, prompt, leitura real ou persistência após reinício. Pendentes HSTS, conteúdo misto, revogação de certificado, phishing, download inseguro, CORS, terceiros, matriz SameSite e fronteiras de arquivos locais. |
| P0/P1 · 8. Sessão e dados | Principal ausente ou truncado com temporário íntegro em 50, 100 e 500 abas, ordem, pins, exclusão de abas privadas, 1.004 abas em disco. Quota local excedida, limpeza das chaves de teste e nova gravação, bookmark HTML, cookies e localStorage entre perfis | Faltam queda do processo principal durante gravação e falha simultânea das duas cópias. Sincronização iCloud fora do escopo do port. |
| P1 · 4. Formulários | Required, readonly, disabled, texto misto, preferência de preenchimento, seleção nativa múltipla e cancelamento com preservação de anexos | IME físico, teclado virtual, arraste de arquivos, anexos enormes, filtro accept negativo, preenchimento real e cofres |
| P1 · 5. Renderização | Zoom direto do WebView em 25%, 200% e 500%, fonte inexistente, layout RTL com 12 mil elementos, imagem quebrada, animação, canvas 2D, temas, tipografia em 96–192 DPI, vídeo em tela cheia, PDF gerado e diálogo de impressão cancelado | Capturas não equivalem à comparação visual. Faltam viewport extremo, codecs e autoplay em hardware, leitor PDF e impressão física. |
| P1 · 7. Rede | Loopback, atraso de 350 ms na resposta, recusa, recuperação e redirecionamentos | Atraso fixo não reproduz 3G. Faltam DNS, IPv6 exclusivo, portal cativo, proxy, timeout real, 304, atualização de service worker, range, retomada, grandes transferências e streaming instável. |
| P2 · 9. Acessibilidade | Foco programático, teclado nas extensões, Esc em vídeo, redução de animações do arraste e consulta de mídia | Sem Narrador, inspeção UI Automation, contraste medido, skip link por teclado, ordem completa ou mudança da preferência de movimento do SO |
| P2 · 10. Desempenho | Pintura de 1.001 linhas, troca de abas aquecidas e suspensão por pressão simulada de memória | Não mede bateria, vazamentos prolongados, GPU real, processo com GPU desligada, uso sustentado de CPU, DevTools aberto nem página travada indefinidamente |
| P2 · 11. Localização | UTF-8 inválido e BOM via TextDecoder, ano em São Paulo, número pt-BR, RTL, CJK, emoji e textarea longa com quebra de linha | Sem troca do locale do Windows, charset definido por meta ou composição real |
| P2 · 12. Extras | Preferências e menus de extensões de teste, favoritos, modo privado, impressão, atalhos, restauração e instalação | Faltam tradução, correção ortográfica, busca em página, persistência de zoom e matriz de conflitos de atalhos |

## Medições e rastreabilidade

Na [execução de referência no Windows](https://github.com/hc6q/Search-Win/actions/runs/53196955469), o código `c075be6` passou em 579 asserções de modelo e nos testes de interface. Foram registradas 41 entradas na resolução de endereços. A faixa com 500 abas adicionais manteve apenas dois WebViews ativos. O loop terminou em 20 requisições e o retorno do POST preservou o valor do campo.

| Operação | Resultado |
|---|---:|
| Leitura do modelo de 1.004 abas, média de 50 leituras | 3,43 ms |
| Primeira pintura de 1.001 linhas | 2,02 ms |
| Seleção e pintura, média de 100 ciclos | 1,30 ms |
| Seleção e pintura no modo de ícones | 0,70 ms |
| Troca entre duas páginas já carregadas | 15,56 ms |
| Troca entre página comum e privada já carregadas | 17,60 ms |

São medições internas de uma execução em VM compartilhada. Não incluem a latência até a apresentação física do quadro na tela nem o carregamento de 1.004 sites.

Para repetir, execute `dotnet run --project Windows/tests -c Release` na raiz do projeto. Os testes do WebView2 exigem Windows, WebView2 Evergreen e a compilação com `SMOKE` do [workflow do Windows](https://github.com/hc6q/Search-Win/blob/windows/.github/workflows/windows.yml). Os resultados aparecem em `compatibility.log` e `timings.log`.

## Falhas do processo, offline e TLS

A [rodada adicional no Windows](https://github.com/hc6q/Search-Win/actions/runs/53197650001) usou o mesmo código de produção com novos testes isolados em `219bcf1`. O processo de renderização da aba foi encerrado pelo comando de teste do Chromium. O Search recarregou a página automaticamente, o servidor recebeu uma nova requisição e o documento voltou a responder. Isso não simula perda de energia nem encerramento de todo o navegador.

Ao emular ausência de rede via DevTools, o painel de erro apareceu. Após reativar a rede, uma navegação nova carregou normalmente. O teste não comprova reconexão automática em todos os cenários.

Os primeiros ensaios TLS falharam no servidor de teste antes de identificar um erro de certificado. A rodada válida usou o provedor de chaves do Windows, sem instalar uma raiz confiável. O WebView2 bloqueou dois certificados autoassinados, um dentro do prazo e outro vencido, antes do envio de qualquer requisição HTTP. O evento registrou `CertificateIsInvalid` e o Search apresentou o painel de erro em ambos. Ainda falta um certificado vencido com cadeia confiável para isolar a validade.

## Instalação

O [instalador da Alpha 58](https://github.com/hc6q/Search-Win/actions/runs/53196958808) atualizou uma cópia da Alpha 57 com o navegador aberto e recuperou a aba de teste. Reinstalação, cancelamento, arraste e preservação da sessão na desinstalação passaram. Os [hashes](https://github.com/hc6q/Search-Win/actions/runs/53197280066) conferem com os downloads. O código do atualizador reconheceu o feed publicado e verificou o instalador. Essa checagem não simula uma corrida entre o atualizador e uma gravação pendente de perfil.

## Redirecionamentos e histórico extenso

A [execução final](https://github.com/hc6q/Search-Win/actions/runs/53198349802) confirmou o bloqueio de respostas HTTP 302 para `javascript:void(0)` e `data:text/plain,blocked`. O endereço permaneceu HTTP local. O primeiro bloqueio não mostrou um painel, o segundo mostrou. A verificação cobre esses dois destinos e não representa todos os links, popups e esquemas externos.

Em 250 chamadas imediatas a pushState, o último índice observado foi 199, correspondente à 200ª chamada. O endereço da aba acompanhou o último estado aceito. Em dois lotes de 125 separados por 10,5 segundos, o teste chegou ao índice 249 e voltou e avançou no fim do histórico. Não foi verificada a retenção de todas as entradas antigas. O resultado da rajada é específico desta execução e não define um limite universal do navegador.
