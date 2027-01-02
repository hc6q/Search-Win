# Search para Windows · Casos de borda das Alphas 58 a 71

A bateria usa a implementação do Search em Windows Forms e WebView2, com perfil de teste, servidor HTTP em loopback e dados sintéticos. A suíte de modelo também roda no Linux com .NET 8. Uma verificação pode cobrir várias entradas. A contagem da suíte inclui testes anteriores do projeto e não representa a quantidade de itens desta lista.

## Alpha 71 · Alteração de contraste e edição dinâmica

- [Troca ao vivo](https://github.com/hc6q/Search-Win/actions/runs/53338251271) · Na máquina descartável do GitHub, o teste desligou e religou o alto contraste em Downloads, Favoritos e Histórico. A cada etapa, aguardou o Windows aplicar a configuração e reativou a janela, sem direcionar o foco a um controle específico. Conferiu a identidade do item selecionado, o foco, o texto da busca e o intervalo selecionado nas duas buscas. O teste exigiu duas capturas consecutivas com as cores de destaque após reativar o contraste. A configuração original foi restaurada e conferida.
- [Primeiras execuções](https://github.com/hc6q/Search-Win/actions/runs/53336848030) · Uma tentativa não registrou Ctrl+B e outra verificou o foco com a janela inativa. Uma [captura posterior](https://github.com/hc6q/Search-Win/actions/runs/53337772881) não encontrou pixels de destaque em Favoritos. A automação passou a esperar o foco no documento, o fim da aplicação da configuração e a estabilização das capturas. O teste não comprova foco contínuo quando o Windows assume o primeiro plano.
- [Edição dinâmica](https://github.com/hc6q/Search-Win/actions/runs/53339516239) · Um componente com Shadow DOM aberto substituiu o campo em foco por uma textarea. O novo editor recebeu Ctrl+Y. A segunda aba recebeu Ctrl+B, e a primeira voltou a receber Ctrl+B após a troca. Ao remover o campo, os comandos voltaram ao navegador sem alterar o estado de edição da outra aba. Na [tentativa inicial](https://github.com/hc6q/Search-Win/actions/runs/53339056006), o segundo editor não registrou Ctrl+B. A execução aprovada verificou a visibilidade, o foco e um callback de requestAnimationFrame antes de enviar a tecla. A entrega imediata durante a mudança de aba permanece em investigação.

## Alpha 70 · Foco em Shadow DOM e alto contraste

- [Reprodução](https://github.com/hc6q/Search-Win/actions/runs/53329427436) · Tab moveu o foco de um input para um botão do mesmo componente. A página confirmou o botão, mas o navegador manteve o estado de edição até o teste expirar.
- [Correção no Windows](https://github.com/hc6q/Search-Win/actions/runs/53329747036) · O Search observa as raízes abertas encontradas ao seguir o foco, pois a janela pode não receber os eventos internos. Tab e Shift+Tab percorreram um input e um botão externos e uma textarea e um botão aninhados. O teste consultou o destino dos três comandos a cada parada. A textarea recebeu Ctrl+B, Ctrl+Y e Ctrl+Shift+V, e o input recebeu Ctrl+B no retorno. A página cancelou a ação padrão. O teste não colou dados nem inspecionou raízes fechadas.
- [Alto contraste no Windows](https://github.com/hc6q/Search-Win/actions/runs/53330430570) · O teste adicional iniciou o Search em uma máquina descartável do GitHub com alto contraste ativo. Confirmou movimento reduzido, cores de janela e texto, foco nas buscas e nas listas, e pixels de fundo e texto de destaque em linhas selecionadas de Downloads, Favoritos e Histórico. A rotina restaurou e conferiu o estado anterior do alto contraste. O teste usa o esquema disponível na máquina. A troca durante o uso, outros esquemas e o Narrador ainda precisam de validação.

## Alpha 69 · Quadros incorporados, histórico e alto contraste

- [Atalhos entre origens](https://github.com/hc6q/Search-Win/actions/runs/53322131534) · A página principal usou 127.0.0.1 e o quadro usou localhost na mesma porta. A página verificou a separação de origem e aceitou respostas apenas do quadro e da origem esperados. Tab entrou na textarea incorporada. O quadro confirmou Ctrl+B, Ctrl+Y e Ctrl+Shift+V sem fazer uma colagem real. Ao sair pelo teclado, um botão devolveu os atalhos ao navegador e um campo principal recebeu Ctrl+B. Após Voltar, o teste entrou novamente no quadro e confirmou Ctrl+Y. Avançar devolveu os atalhos ao navegador.
- [Controle sem quadro](https://github.com/hc6q/Search-Win/actions/runs/53323318142) · A navegação registrou back_forward, pageshow.persisted=false e ausência do marcador JavaScript anterior. O foco estava em BODY. O campo recebeu Ctrl+B após recuperar o foco por código. O motor não retornou motivos para a ausência de restauração. Nenhum dos dois testes demonstrou uso de BFCache ou restauração automática do cursor.
- [Cores do sistema](https://github.com/hc6q/Search-Win/actions/runs/53322684573) · Com a opção de alto contraste passada diretamente à rotina de renderização, o teste comparou os fundos e textos dos três painéis com as cores do Windows, validou os nomes acessíveis das buscas e encontrou 19.566 pixels de destaque e 375 de texto de destaque na linha selecionada de Downloads. Os totais variam por execução. O teste não alterou as configurações do Windows, nem avaliou a fala do Narrador ou uma transição real entre temas.

## Alpha 68 · Atalhos em campos editáveis

- [Teste no Windows](https://github.com/hc6q/Search-Win/actions/runs/53315606579) · SendKeys enviou Ctrl+B, Ctrl+Y e Ctrl+Shift+V a input, textarea e contenteditable. A página local registrou e cancelou os nove eventos de teclado. O teste conferiu a tecla lógica e os modificadores, a URL, a aba e a quantidade de abas. Ctrl+L focou o endereço. Após focar um botão da página, a consulta de comandos reconheceu os três atalhos. A [primeira tentativa](https://github.com/hc6q/Search-Win/actions/runs/53315190572) não registrou Ctrl+B usando o código físico e uma espera fixa.
- [Teste adicional](https://github.com/hc6q/Search-Win/actions/runs/53316147752) · Em uma aba privada, o editor rico recebeu Ctrl+B, Ctrl+Z e Ctrl+Y sem interceptação pelo código da página. Após cada tecla, a verificação consultou o peso da fonte, o foco, o conteúdo e a aba ativa. A consulta de comandos também confirmou que a barra de endereço deixa as três combinações para o campo quando tem foco.
- Limites · A primeira página cancelou a ação padrão e não colou dados reais. O resultado de uma colagem depende do editor. O navegador cede as três combinações a quadros incorporados em foco sem inspecionar o documento interno. Faltam testes entre origens, com retorno pelo histórico, teclados físicos, remapeamentos e editores personalizados que não sinalizam seu estado de edição.

## Alpha 67 · Foco, teclado e contraste

- [Windows](https://github.com/hc6q/Search-Win/actions/runs/53308794690) · O teste definiu o foco inicial por código e enviou teclas com SendKeys. Tab e Shift+Tab percorreram Clear list e In progress. Enter abriu o painel do WebView2 na aba correta. O teste também recriou a lista e confirmou o foco e a identidade da entrada selecionada.
- Com dois arquivos pausados, Enter abriu o menu e Esc devolveu o foco sem alterar os downloads. Espaço abriu o menu de novo. A seta para baixo e Enter retomaram second.txt. Após a conclusão, o foco estava em Resume first.txt e Enter retomou o arquivo restante. O histórico privado permaneceu intacto.
- [Windows UI Automation](https://github.com/hc6q/Search-Win/actions/runs/53309395611) · Depois da publicação, uma consulta em outra thread confirmou o foco de teclado, o tipo de botão, o nome, a visibilidade, a disponibilidade e o suporte a Invoke em In progress, Clear list, Resume… e Resume first.txt. A inspeção não valida a fala do Narrador nem o percurso inteiro a partir de uma página web.
- A razão de contraste calculada pelas luminâncias relativas do texto secundário e dos fundos normal e selecionado foi de 5,49 e 4,77 no tema claro, 5,62 e 4,54 no escuro. O teste usa as cores configuradas no painel de downloads. Não mede a tela física, as bordas suavizadas, temas personalizados nem o alto contraste do Windows.

## Alpha 66 · Retomada e confirmação de sobrescrita

- [Windows, versão publicada](https://github.com/hc6q/Search-Win/actions/runs/53295459880) · O servidor local encerrou a primeira resposta e interrompeu a segunda conexão. Na segunda parada, o teste acionou Resume por PerformClick no painel do Search. O botão estava visível sem In progress e sumiu ao concluir. A comparação byte a byte dos 3.145.801 bytes passou. O histórico registrou o arquivo uma vez. Dois destinos distintos da mesma URL também passaram.
- [Windows, testes posteriores à publicação](https://github.com/hc6q/Search-Win/actions/runs/53297627239) · O painel privado não mostrou os controles da transferência normal interrompida. Na janela Salvar como, a automação selecionou o arquivo existente pela lista da pasta descartável, acionou Salvar, escolheu No e fechou a janela. O evento já indicava cancelamento pelo navegador. O conteúdo dos dois arquivos, a quantidade de arquivos, o endereço da página e o histórico permaneceram iguais.
- Limites · A confirmação foi verificada no Windows em inglês. A retomada exige uma operação disponível no WebView2 e a aba de origem aberta. O teste de isolamento verifica os controles de transferência, sem avaliar a visibilidade do histórico anterior.

- [Submenu e isolamento](https://github.com/hc6q/Search-Win/actions/runs/53302333656) · Duas respostas locais ficam abertas na metade do corpo. O teste pausa as duas operações na mesma aba privada e usa PerformClick no submenu para retomar second.txt. A primeira operação permaneceu interrompida, sem transição de estado ou avanço de bytes. A verificação usa URI e destino, pois a [comparação de referências](https://github.com/hc6q/Search-Win/actions/runs/53302031130) falhou mesmo com os 32.768 bytes inalterados. O botão individual retomou first.txt. Os dois conteúdos conferiram byte a byte e o histórico permaneceu intacto. Os controles ficaram ocultos no painel normal e no painel privado de outro perfil. A verificação cobre a interface na mesma janela com nomes distintos e conexões mantidas abertas.
- [Ambiente de entrada](https://github.com/hc6q/Search-Win/actions/runs/53301785553) · InputLanguage.InstalledInputLanguages retornou apenas en-US. A composição real de CJK continua pendente.

## Alpha 65 · Abertura pendente, interrupções e arquivos existentes

O [teste de abertura](https://github.com/hc6q/Search-Win/actions/runs/53288639519) observou os eventos do painel nativo durante a troca para outra aba. A transferência continuou ativa e o painel permaneceu fechado. No segundo cenário, uma espera exclusiva da compilação SMOKE reteve a verificação de abertura até a conclusão real da transferência. Com a aba de origem ainda em foco, o painel não apareceu. Isso verifica a ordem dos eventos, sem impor um tempo máximo para o download.

No [teste de interrupções](https://github.com/hc6q/Search-Win/actions/runs/53288707700), o servidor local truncou a primeira resposta após 1.048.576 bytes. A segunda resposta enviou mais 1.048.576 bytes e encerrou a conexão com um reset TCP. Os pedidos Range começaram em 1.048.576 e 2.097.152. O teste precisou chamar Resume() após a interrupção persistente. A terceira resposta completou o arquivo de 3.145.801 bytes, verificado byte a byte. A página original permaneceu aberta e o histórico registrou uma entrada. Falta validar a retomada desse caso pelos controles da interface, sem chamada direta à API.

O [teste de conflito](https://github.com/hc6q/Search-Win/actions/runs/53288783407) usou uma pasta temporária com fixture.txt preexistente e o salvamento automático. O WebView2 escolheu fixture (1).txt sem substituição do caminho pelo teste. O original preservou o conteúdo, a nova cópia recebeu os dados esperados e apenas o novo caminho entrou no histórico. O cenário não cobre a confirmação manual de sobrescrita nem conflitos com arquivos bloqueados.

## Alpha 65 · Painel de downloads e HTTPS

A [execução de diagnóstico](https://github.com/hc6q/Search-Win/actions/runs/53282726454) detectou que o painel desaparecia durante a troca para a aba do arquivo. O Search agora espera 150 ms e verifica foco, aba, controlador e atividade da transferência antes de pedir a abertura. Uma troca para outro destino durante esse intervalo invalida o pedido.

Na [suíte do Windows](https://github.com/hc6q/Search-Win/actions/runs/53283493733), a ação “In progress” abriu o painel na aba de origem. Após 500 ms, o teste confirmou que continuava aberto. Em seguida, usou Windows UI Automation para invocar Pause e Resume no painel do WebView2. Verificou a interrupção, a possibilidade de retomar, a ausência de conclusão prematura e o retorno ao estado ativo. Os dois arquivos foram comparados byte a byte e cada destino teve uma entrada no histórico. O teste usa os nomes em inglês do ambiente de CI e invoca os controles pela interface de acessibilidade.

### Cookies recebidos pelo servidor HTTPS

Uma página em 127.0.0.1 e outra em localhost fizeram requisições para 127.0.0.1. O servidor HTTPS local registrou somente a presença dos quatro marcadores sintéticos. Os oito resultados abaixo descrevem as requisições recebidas. HttpOnly restringe a leitura pelo JavaScript e permite envio pelo navegador quando a política do cookie autoriza.

| Origem da página | Credenciais | Equilibrado | Estrito |
|---|---|---|---|
| Mesma origem | include | Strict, Lax, None, None com HttpOnly | Strict, Lax, None, None com HttpOnly |
| Outro site | include | None, None com HttpOnly | None, None com HttpOnly |
| Mesma origem | omit | Nenhum | Nenhum |
| Outro site | omit | Nenhum | Nenhum |

A compilação de testes aceitou apenas o certificado temporário criado para a porta e os hosts locais do cenário, sem instalar raiz de confiança. Ao final, removeu a exceção e os marcadores e restaurou a preferência do perfil. Os testes seguintes verificaram a recusa de certificados não confiáveis e expirados. A igualdade entre os dois modos neste par de hosts locais não permite concluir como o WebView2 classifica rastreadores públicos.

### Entrada de texto na barra de endereço

O [teste posterior](https://github.com/hc6q/Search-Win/actions/runs/53284646948) enviou WM_IME_CHAR com SendMessageW ao campo nativo de uma aba nova. O teste aguardou a entrega dos caracteres, verificou o cursor após A😀日本中文한, pressionou Esc pelo manipulador da barra e reabriu o campo. A substituição dos cinco caracteres por 語 resultou em A😀語B, com o cursor na posição UTF-16 4 e rascunho atualizado. A aba não navegou. Esta etapa cobre a entrega de texto confirmado, sem simular a janela de candidatos, teclas físicas ou composição parcial na barra.

## Alpha 64 · Cookies em iframes e cancelamento de composição

O [teste no Windows](https://github.com/hc6q/Search-Win/actions/runs/53276306659) usou uma página em fixture.test e dois iframes com origens HTTPS virtuais do WebView2. Cada origem recebeu quatro cookies sintéticos com Secure. O teste conferiu a presença dos quatro no perfil antes de medir a visibilidade por JavaScript e os removeu ao final.

| Cookie | Mesma origem | Outro site (cookie-frame.test) |
|---|---|---|
| SameSite=Strict | Visível | Oculto |
| SameSite=Lax | Visível | Oculto |
| SameSite=None | Visível | Visível |
| SameSite=None com HttpOnly | Oculto | Oculto |

O teste também admite que uma política mais restritiva oculte todos os cookies no iframe de terceiros. A tabela mostra o resultado observado nesta execução. A medição de document.cookie não determina quais cookies o navegador envia nos cabeçalhos HTTP nem verifica certificados TLS ou cookies particionados.

No [teste de cancelamento](https://github.com/hc6q/Search-Win/actions/runs/53276348616), o WebView2 recebeu texto provisório após o emoji em A😀B. Cada cancelamento restaurou o valor original e o cursor no índice UTF-16 3, com um único evento compositionend. Uma nova composição confirmou 日本, 中 e 한 em execuções separadas. O teste usou o protocolo de depuração em um campo da página. Faltam o IME físico e os controles nativos da barra de endereço.

## Alpha 64 · Seleção, restauração e entrada de texto

O [teste do menu de seleção](https://github.com/hc6q/Search-Win/actions/runs/53255105294) selecionou uma frase e depois uma URL em uma página local. O teste abriu o menu real do WebView2 e conferiu as ações, os buscadores e a mudança de estado de “Ir ao endereço da web”. Os testes de modelo validaram também a codificação de consultas e fragmentos. A impressão de uma seleção, a entrega de pesquisas a serviços externos e a resolução de destaques em páginas dinâmicas não foram verificadas de ponta a ponta.

No [teste de recuperação](https://github.com/hc6q/Search-Win/actions/runs/53270156491), a cópia de sessão da atualização da Alpha 63 para a 64 recebeu E_ABORT duas vezes no painel central. Depois de fechar esse painel, o teste acionou o comando de Ctrl+Shift+T. A contagem por página foi 1/3/1. As páginas laterais conservaram as instâncias e os valores JavaScript. O teste verificou a seleção e a ausência de duplicatas no arquivo salvo. Ele não exige restaurar automaticamente o arranjo de três painéis.

Na [simulação de IME](https://github.com/hc6q/Search-Win/actions/runs/53270213402), o teste enviou as composições にほん, zhong e 하 ao WebView2 e confirmou 日本, 中 e 한. O campo preservou o emoji e o texto adjacente. O teste verificou início, atualização e um único encerramento por composição. O método usa o protocolo de depuração em uma página descartável e não cobre a interface física do IME nem o campo nativo do navegador.

## Fechamento de painel e busca na página

- [Atualização e fechamento](https://github.com/hc6q/Search-Win/actions/runs/53252820654) · Uma cópia da sessão atualizada da Alpha 62 para a 63 recebeu dois E_ABORT simulados no painel central. Com o aviso visível, o teste acionou o comando de Ctrl+W. O foco passou para o painel esquerdo. Os dois documentos mantiveram o estado JavaScript e ocuparam metade da área cada, descontado o divisor. A leitura do arquivo salvo confirmou a divisão em 50/50, a seleção, o pin, o áudio silenciado e a aba em segundo plano.
- [Busca no Windows](https://github.com/hc6q/Search-Win/actions/runs/53252893195) · O comando de Ctrl+F abriu o diálogo com foco no campo. Cancelar preservou a aba. Confirmar “órbita42” com espaços nas extremidades encontrou duas ocorrências. F3 avançou e voltou à inicial. O termo ausente retornou zero resultados. A suíte de modelo passou com 595 asserções.

Os testes usam dados sintéticos e acionam comandos por código. A causa do E_ABORT espontâneo e os conflitos de teclado físico com páginas continuam em aberto. As mudanças se limitam aos testes e à documentação.

## Recuperação manual, filtro de arquivo e painel de downloads

O [teste do instalador](https://github.com/hc6q/Search-Win/actions/runs/53251888494) repetiu a atualização da Alpha 62 para a 63 e abriu uma segunda cópia isolada da sessão salva. O teste gerou E_ABORT duas vezes após configurar os scripts do painel central. Após 400 ms com o aviso visível, ainda havia duas tentativas. A ação do botão de recuperação abriu a página na terceira. Os vizinhos abriram uma vez cada. Uma variável JavaScript gravada em ambos durante a falha manteve o valor e pôde ser incrementada após a recuperação. O teste não reproduz uma falha espontânea no computador do usuário.

O [seletor nativo](https://github.com/hc6q/Search-Win/actions/runs/53251943761) aceitou o caminho digitado de outside-filter.csv, com oito bytes, mesmo com a sugestão HTML `accept=".txt"`. O teste verificou o evento de alteração, o nome, o tamanho e a ausência do caminho real no valor do campo. O arquivo foi criado no perfil de teste e removido sem upload. O filtro orienta a escolha e não garante a validação do tipo.

Na [suíte de downloads](https://github.com/hc6q/Search-Win/actions/runs/53252016134), após a segunda transferência terminar, a ação “In progress” voltou à aba original e abriu o diálogo nativo. A API pausou a primeira transferência e o Search deixou de indicar atividade sem registrar conclusão. A retomada reativou o indicador. Os dois arquivos conferiram byte a byte e tiveram uma entrada cada. Falta acionar os controles internos do diálogo com mouse ou teclado.

## Recuperação dos painéis e downloads simultâneos após a Alpha 63

O [teste do instalador](https://github.com/hc6q/Search-Win/actions/runs/53246133312) atualizou da Alpha 62 para a 63 e verificou três documentos locais após o reinício automático. Em seguida, o executável de teste abriu uma cópia temporária do arquivo de sessão resultante. Os títulos dos documentos mudaram novamente para comprovar nova renderização. A injeção de falhas fica restrita à compilação SMOKE.

O primeiro painel recebeu E_ABORT antes da criação do controlador e o segundo, já selecionado, após a instalação dos scripts. Cada um descartou a instância interrompida e abriu na segunda tentativa. O terceiro abriu na primeira. A aba em segundo plano permaneceu sem controlador. O teste conferiu os divisores em 30% e 70%, o pin, a seleção e o áudio silenciado. A falha foi induzida na reabertura da cópia. Continua pendente a reprodução espontânea no primeiro reinício do instalador.

A [suíte do Windows](https://github.com/hc6q/Search-Win/actions/runs/53246203039) usou duas respostas de 65.536 bytes com conteúdos diferentes para a mesma URL. O servidor local reteve a segunda metade da primeira resposta até a conclusão da outra transferência. O Search manteve um download ativo e terminou com dois arquivos íntegros, uma entrada por destino e nenhuma transferência pendente. Os destinos foram escolhidos por código. Falta verificar a confirmação de sobrescrita pelo seletor. A colisão automática e o painel foram testados em execuções posteriores.

## Downloads e atualização na Alpha 62

A [execução de diagnóstico](https://github.com/hc6q/Search-Win/actions/runs/53240753159) registrou dois eventos de início e uma conclusão para o mesmo arquivo. O contador ainda marcava um download ativo. O Search agora acompanha as operações por aba e, ao concluir, descarta registros duplicados da mesma URL e do mesmo caminho final.

Na [execução corrigida](https://github.com/hc6q/Search-Win/actions/runs/53241108781), o servidor local encerrou a conexão após 1.048.576 bytes. O WebView2 retomou automaticamente com Range e recebeu o trecho restante por HTTP 206. Os 3.145.801 bytes coincidiram com a carga gerada. O Search manteve a página anterior, registrou o arquivo uma vez e liberou o estado de download ativo. O teste escolhe o destino por código. Ele admite chamar Resume se necessário e registra o modo observado. Não houve clique no painel nem teste com dois arquivos simultâneos.

A [atualização real da Alpha 61](https://github.com/hc6q/Search-Win/actions/runs/53241112371) verificou títulos alterados nos três documentos locais depois do reinício, seleção, divisores, pin, áudio silenciado e aba em segundo plano. Os [cancelamentos de popup](https://github.com/hc6q/Search-Win/actions/runs/53239968636) ocorreram em uma execução separada. A hipótese de E_ABORT durante a atualização ainda requer reprodução.

## Zoom por aba na Alpha 63

O [teste anterior](https://github.com/hc6q/Search-Win/actions/runs/53241620878) aguardou em vão a sincronização de 25% com o modelo da aba após mudar a escala diretamente no WebView2. Os comandos do Search agora leem a escala efetiva após aplicá-la e marcam a sessão para gravação.

A [suíte Windows](https://github.com/hc6q/Search-Win/actions/runs/53241977356) verificou os limites de 25% e 500%, 200%, a redefinição para 100% e os comandos de ampliar e reduzir. O teste invoca as ações associadas às teclas. A entrega de atalhos físicos entre a página e a janela continua pendente.

Na recuperação após encerramento abrupto, o teste gravou valores distintos para uma aba fixada na primeira gravação e na substituição de uma sessão existente. A recuperação trouxe 225% no primeiro caso e manteve os 175% da última gravação válida no segundo. A outra aba ficou em 100%. Essa etapa verifica os valores na sessão, sem abrir a aba fixada em outro monitor.

## Busca em página após a Alpha 63

A [primeira verificação](https://github.com/hc6q/Search-Win/actions/runs/53242499539) exigiu índice −1 para a ausência de seleção. Na [execução com registro do índice](https://github.com/hc6q/Search-Win/actions/runs/53242809144), o WebView2 informou contagem 0 e índice 0. A verificação exige contagem zero e nenhum índice positivo, pois as ocorrências começam em 1. O teste também buscou “órbita42” duas vezes na mesma página, avançou e completou a volta com a ação de F3. O teste posterior ampliou a cobertura para o diálogo de Ctrl+F. Conflitos de teclado com sites continuam pendentes.

## Abertura de abas interrompida na Alpha 61

O aviso da versão anterior recomendava verificar o Runtime até quando a falha era um cancelamento. O novo tratamento distingue E_ABORT (0x80004004) e cancelamento de tarefa. Quando o cancelamento ocorre antes da navegação, o Search descarta o controlador incompleto e aguarda 180 ms para uma única nova tentativa. A tentativa pendente perde a validade se a aba for fechada ou substituída. Uma falha persistente oferece recuperação dentro da própria aba.

A [suíte de inicialização](https://github.com/hc6q/Search-Win/actions/runs/53203593993) simula uma exceção COM com o mesmo código antes de criar o controlador. O [teste de atualização](https://github.com/hc6q/Search-Win/actions/runs/53203598313) abre uma aba na versão anterior, fecha o aplicativo, instala a nova versão, confirma o reinício e verifica a sessão em disco. Isso não reproduz uma falha espontânea no ambiente original nem comprova que o Runtime local esteja com defeito.

## Service worker e cookies em loopback

Na [execução de rede](https://github.com/hc6q/Search-Win/actions/runs/53203088243), a página obteve a resposta da versão 1 do service worker, solicitou a atualização, recebeu a resposta da versão 2 e removeu o registro. O teste usou ativação imediata e não cobre múltiplos clientes mantendo a versão anterior ativa.

Na requisição com credenciais entre 127.0.0.1 e localhost, o cookie SameSite Strict ficou ausente. O cookie SameSite None com Secure apareceu na segunda leitura. Essa observação vale para o perfil e os hosts locais usados. O comportamento em sites HTTPS públicos pode variar conforme a prevenção de rastreamento.

## Troca de abas durante a recuperação

O [teste de alternância](https://github.com/hc6q/Search-Win/actions/runs/53233711921) alternou entre abas doze vezes e deixou a aba em recuperação em segundo plano. A recuperação não alterou o foco. Em outro cenário, navegar para um endereço diferente durante a espera invalidou a tentativa anterior.

O [teste posterior à publicação](https://github.com/hc6q/Search-Win/actions/runs/53234106864) injetou o erro em duas abas após configurar o WebView2 e os scripts. Cada aba teve uma tentativa adicional. As duas instâncias antigas foram descartadas, as novas carregaram as páginas e os scripts, e a segunda aba continuou selecionada. O teste foi executado separadamente da atualização.

## Sugestões e navegação de formulários na Alpha 60

A [suíte no Windows](https://github.com/hc6q/Search-Win/actions/runs/53202535831) registrou 595 asserções de modelo e a verificação da lista de sugestões. O domínio iniciado por “а” cirílico foi mostrado como `xn--pple-43d.test` na sugestão de troca de aba. Favoritos e histórico mostram o host no detalhe. Um controle ASCII manteve seu título. Os testes incluem IDN já codificado, subdomínio internacionalizado, destino com parâmetros e fragmento, e exclusão desses IDNs da conclusão automática por frequência. Punycode ajuda a identificar diferenças e não garante detecção de fraude.

No [teste HTTP local](https://github.com/hc6q/Search-Win/actions/runs/53202201999), avançar para a resposta de um formulário e depois voltar a ela a partir de outra página não gerou novas requisições ao destino POST. O servidor continuou com os dois POSTs já esperados, um original e outro explicitamente confirmado. O cenário usou histórico recente. A resposta após expiração ou descarte do cache ainda precisa de validação.

| Redirecionamento de 127.0.0.1 para localhost | Método no destino | Corpo | Cookie exclusivo da origem inicial |
|---|---|---|---|
| 303 | GET | Vazio | Ausente |
| 307 | POST | Preservado | Ausente |
| 308 | POST | Preservado | Ausente |

O teste usou origens locais distintas e dados fictícios. A preservação do corpo em 307 e 308 significa que a mudança de origem pode transferir os dados do formulário ao destino. O resultado de isolamento vale para o cookie vinculado ao host testado.

## Confirmação de reenvio na Alpha 59

[Antes da mudança](https://github.com/hc6q/Search-Win/actions/runs/53199389059), o teste de Ctrl+R logo após uma submissão registrou dois POSTs idênticos no servidor local. A [versão corrigida](https://github.com/hc6q/Search-Win/actions/runs/53199873986) foi testada com o mesmo corpo sintético. O teste acionou os botões da janela de confirmação e verificou as requisições recebidas.

| Etapa | POST acumulados | GET no destino | Resultado |
|---|---:|---:|---|
| Envio inicial | 1 | 0 | Documento de resposta aberto |
| Ctrl+R e Cancel | 1 | 0 | Documento preservado, sem painel de erro |
| Ctrl+R e Continue | 2 | 0 | Um novo POST com o mesmo conteúdo |
| Voltar | 2 | 0 | Campo de formulário recuperado |

A proteção cobre recargas de documento que o WebView2 classifica como Reload e que repetiriam o POST ao destino. Ela não evita dois cliques no botão de envio do site, requisições JavaScript, nem substitui a proteção contra duplicação no servidor. Não houve envio de dados pessoais nem transações reais.

## Recuperação após encerramento do processo principal

Na [execução do Windows em 8dbe0c0](https://github.com/hc6q/Search-Win/actions/runs/53199158994), o processo do Search terminou abruptamente depois de descarregar a nova sessão para o disco e renomear o arquivo para `session.json.tmp`, antes da troca do arquivo principal. Cada cenário iniciou outra instância com o mesmo perfil temporário.

| Estado anterior | Resultado no reinício |
|---|---|
| Primeira gravação, sem arquivo principal | Recuperou a versão temporária completa |
| Sessão válida e temporário mais recente | Abriu o último arquivo principal confirmado. A alteração mais recente do pin não persistiu |

Os dois testes verificaram a posição da aba ativa, a URL da aba fixada, a ausência dos marcadores privado e de rascunho no temporário e a gravação posterior sem resíduos de `.tmp`. O ponto de interrupção só existe na compilação de teste. Não houve queda de energia nem interrupção no meio da escrita de bytes.

## Barra superior e arquivo grande

A barra em modo de leitura mostrou `xn--pple-43d.test` para um nome iniciado por “а” cirílico, `xn--bcher-kva.test` para `bücher.test` e manteve `apple.test` para o controle ASCII. A verificação usou a propriedade de texto da barra e não fez consultas DNS. Ainda faltam o modo de edição e as sugestões.

O seletor nativo abriu um arquivo de 268.435.473 bytes. A página confirmou o tamanho pelo campo de arquivo e leu os 17 bytes finais com a File API. Não houve upload ou processamento do arquivo inteiro.

## Cache HTTP, falha de transferência e isolamento

O [teste de rede em 9da02f8](https://github.com/hc6q/Search-Win/actions/runs/53199303146) rodou em loopback usando duas origens, uma com endereço IPv4 e outra com o nome localhost.

- Após a primeira leitura, o servidor recebeu o ETag em `If-None-Match`. A resposta 304 permitiu à página recuperar o conteúdo original do cache.
- Uma resposta que terminou após 8 dos 16 bytes prometidos gerou erro de leitura. Outra requisição explícita com `Range: bytes=8-` recebeu 206 e os oito bytes restantes corretos. A Alpha 62 ampliou esse teste para uma transferência real. O uso dos controles do painel segue pendente.
- A página leu a resposta com CORS autorizado. Sem autorização, a requisição chegou ao servidor e o navegador impediu que o código da página lesse a resposta.
- O cookie HttpOnly com SameSite Strict ficou oculto de document.cookie no caminho correspondente e foi enviado ao servidor na mesma origem. Isso não verifica cookies de terceiros.

## Verificações posteriores à publicação

A [rodada em 7f3d3dd](https://github.com/hc6q/Search-Win/actions/runs/53200795018) ampliou o cenário de substituição para duas janelas. A primeira tentativa de teste verificava o estado sem aguardar a inicialização completa. Depois de aguardar a seleção inicial em ambas, o teste confirmou as abas ativas, a posição do pin, a exclusão dos dados privados e os índices selecionados salvos em disco. Não foi necessário alterar a restauração no aplicativo.

Em dois formulários locais, o servidor registrou o mesmo método POST e o mesmo corpo no endereço inicial e no destino de redirecionamentos 307 e 308. Isso verifica o envio original dentro da mesma origem. Não cobre a volta pelo histórico a um documento enviado por POST.

## Falhas reproduzidas na Alpha 58

1. Sem protocolo, a entrada fictícia `name:dummy@example.test` se tornava uma URL de pesquisa. A versão corrigida recusa esse formato antes de construir a consulta. O teste só examinou a string produzida. Não há evidência de envio de dados reais. Uma URL válida com `@` no caminho continua funcionando.
2. [Um loop de respostas 302](https://github.com/hc6q/Search-Win/actions/runs/53196612263) terminava com `ConnectionAborted` e sem mensagem. O Search passou a mostrar o erro de redirecionamento no limite observado e quando o motor informa `RedirectFailed`. O reconhecimento do limite usa a contagem de redirecionamentos e o endereço final. Outros runtimes podem reportar o erro de forma diferente.
3. [O primeiro teste de 204](https://github.com/hc6q/Search-Win/actions/runs/53196311916) esperava o status 204 no evento de conclusão. O motor informou um cancelamento. A asserção agora confirma a requisição no servidor, a preservação do endereço anterior, o fim do carregamento e a ausência de painel de erro.

## Cobertura por prioridade

| Área | Exercitado | Ainda em aberto ou parcial |
|---|---|---|
| P0 · 1. Endereço | Entrada vazia, espaços, HTTPS incompleto, localhost, IPv6, porta, credenciais, tamanhos de 2.049 e 65.537 caracteres no caminho, mil parâmetros, fragmentos, controles, espaços, %, %ZZ, IDN, punycode, domínio de alfabetos mistos, esquemas, barras, ../, ponto final e caixa | A função de resolução manteve o domínio de alfabetos mistos em Unicode. Isso não comprova proteção contra homógrafos. Sem protocolo, porta inválida, tel, mailto e esquema personalizado podem virar pesquisas. A rejeição de javascript digitado não cobre links nem todos os redirecionamentos. O teste de tamanho chama a função diretamente, sem simular colagem na UI. |
| P0 · 2. Navegação | 302 com voltar e avançar, pushState, replaceState, hash, 204, 404, POST e voltar, loop, conexão recusada e nova tentativa, callbacks de login | Retorno a um POST após perda do cache, bfcache comprovado, retenção completa do histórico, downloads por link, política completa de popups e janelas |
| P0 · 3. Abas | Fechar e reabrir pelo comando Ctrl+Shift+T, pins, reordenação, mute, alternância, suspensão, maximização, F11 e vídeo. Faixa com 50, 100 e 500 abas adicionais sob demanda | Não foram carregados 500 sites simultâneos. Faltam duplicação sob carga, timers, indicador sonoro e várias janelas em monitores físicos. |
| P0 · 6. Segurança | CSP com script inline e controle, origem isolada do iframe, isolamento privado, permitir, negar e revogar câmera, microfone, localização, notificações e leitura da área de transferência no perfil descartável | As permissões usam a API do perfil para uma origem fictícia. Sem dispositivo, prompt, leitura real ou persistência após reinício. Pendentes HSTS, conteúdo misto, revogação de certificado, phishing, download inseguro, CORS com credenciais, envio de cookies entre sites públicos via HTTPS, matriz SameSite completa e fronteiras de arquivos locais. |
| P0/P1 · 8. Sessão e dados | Principal ausente ou truncado com temporário íntegro em 50, 100 e 500 abas, ordem, pins, exclusão de abas privadas, 1.004 abas em disco. Quota local excedida, limpeza das chaves de teste e nova gravação, bookmark HTML, cookies e localStorage entre perfis | Faltam queda durante a escrita parcial e falha simultânea das duas cópias. Sincronização iCloud fora do escopo do port. |
| P1 · 4. Formulários | Caracteres confirmados na barra, required, readonly, disabled, composição e cancelamento de IME simulado, texto misto, preferência de preenchimento, seleção explícita fora do filtro accept, seleção nativa múltipla e cancelamento com preservação de anexos | IME físico, teclado virtual, arraste de arquivos, arquivos acima de 4 GiB, preenchimento real e cofres |
| P1 · 5. Renderização | Zoom do WebView e da aba em 25%, 200% e 500%, comando Ctrl+0, fonte inexistente, layout RTL com 12 mil elementos, imagem quebrada, animação, canvas 2D, temas, tipografia em 96–192 DPI, vídeo em tela cheia, PDF gerado e diálogo de impressão cancelado | Capturas não equivalem à comparação visual. Faltam viewport extremo, codecs e autoplay em hardware, leitor PDF e impressão física. |
| P1 · 7. Rede | Pausa e retomada pelo painel via UI Automation, downloads simultâneos da mesma URL, retomada automática por Range, loopback, atraso de 350 ms na resposta, recusa, recuperação e redirecionamentos | Atraso fixo não reproduz 3G. Faltam DNS, IPv6 exclusivo, portal cativo, proxy, timeout real, atualização com várias abas controladas, clique físico nos controles de retomada, grandes transferências e streaming instável. |
| P2 · 9. Acessibilidade | Foco, teclado, UI Automation e contraste de texto em Downloads, alto contraste ativo nas três listas, teclado nas extensões, Esc em vídeo, redução de animações do arraste e consulta de mídia | Faltam Narrador, troca entre esquemas distintos de alto contraste, skip link por teclado, ordem completa e mudança da preferência de movimento do SO |
| P2 · 10. Desempenho | Pintura de 1.001 linhas, troca de abas aquecidas e suspensão por pressão simulada de memória | Não mede bateria, vazamentos prolongados, GPU real, processo com GPU desligada, uso sustentado de CPU, DevTools aberto nem página travada indefinidamente |
| P2 · 11. Localização | UTF-8 inválido e BOM via TextDecoder, ano em São Paulo, número pt-BR, RTL, CJK, emoji e textarea longa com quebra de linha | Sem troca do locale do Windows, charset definido por meta ou composição real |
| P2 · 12. Extras | Preferências e menus de extensões de teste, favoritos, modo privado, impressão, atalhos, diálogo de Ctrl+F, busca Unicode e F3, recuperação do zoom de aba após interrupção, restauração e instalação | Faltam tradução, correção ortográfica, zoom após troca de monitor e matriz de conflitos de atalhos |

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
