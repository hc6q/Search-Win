# Search para Windows · Alpha 71

[Baixar a versão](https://github.com/hc6q/Search-Win/releases/tag/windows-v0.1.0-alpha.71) · [Guia do Windows](WINDOWS.md) · [Medições de suspensão](SESSION-TESTS.md)

## Alpha 71 · Alto contraste com a lista aberta

Ao ativar ou desativar o alto contraste do Windows, **Downloads, Favoritos e Histórico** atualizam as cores sem precisar reabrir a página. O Search mantém o item selecionado e o foco do teclado. Em Favoritos e Histórico, a busca e o trecho de texto marcado também permanecem no lugar.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve seu trabalho antes de atualizar em **Settings → About → Check for updates**. A atualização fecha as abas privadas.

### Evidências da Alpha 71

- A [suíte Windows](https://github.com/hc6q/Search-Win/actions/runs/53338251271) passou com 609 asserções de modelo e seis trocas de alto contraste. Em cada uma das três listas, o teste desativou e reativou o recurso com o Search aberto e verificou as cores e a identidade do item selecionado. Nas buscas, o texto e o trecho marcado foram preservados.
- O Windows retirou a janela do primeiro plano durante as trocas. A automação reativou a janela sem escolher o controle. A lista ou o campo recuperou o foco. O teste restaurou a configuração inicial da máquina descartável.
- O [instalador](https://github.com/hc6q/Search-Win/actions/runs/53338256862) atualizou a Alpha 70, restaurou a aba e passou nos testes de arraste, cancelamento, reinstalação e preservação da sessão após desinstalar. Os [hashes dos três pacotes](https://github.com/hc6q/Search-Win/actions/runs/53338757839) conferiram após o download. Os dois ZIPs passaram na verificação de integridade. O atualizador reconheceu a versão pública e validou o instalador.
- A [suíte da tag](https://github.com/hc6q/Search-Win/actions/runs/53339008889) passou. Após publicar, o [teste de edição dinâmica](https://github.com/hc6q/Search-Win/actions/runs/53339516239) verificou a substituição e remoção de uma textarea e a alternância entre duas abas com editores. A automação aguardou o foco e um quadro visível. Veja os [limites](https://github.com/hc6q/Search-Win/blob/windows/WINDOWS-EDGE-TESTS.md).

### Próximas etapas

1. P1 · Verificar a composição parcial e a janela de candidatos com um IME japonês, chinês ou coreano instalado. O laboratório disponibilizou apenas en-US.
2. P2 · Investigar a entrega da primeira tecla imediatamente após mudar de aba. Separar o tempo de ativação do WebView2 da entrega pelo teclado e verificar se o editor anterior recebe algum evento indevido.
3. P2 · Conferir a leitura pelo Narrador e testar a troca entre dois esquemas distintos de alto contraste. Verificar busca com listas longas e rolagem.
4. Em equipamento físico, verificar uso prolongado de mídia, GPU, bateria, duplo toque, impressão, monitores com escalas diferentes, Esc, DRM, Windows Hello, chave USB, vozes e preenchimento. A assinatura digital permanece pendente.

## Alpha 70 · Atalhos em componentes da página

Ao usar **Tab** ou **Shift+Tab** para sair de um editor e chegar a um botão do mesmo componente, o Search volta a reconhecer os atalhos do navegador. Ao retornar ao campo, **Ctrl+B**, **Ctrl+Y** e **Ctrl+Shift+V** ficam disponíveis para o editor.

A correção inclui componentes com Shadow DOM aberto e aninhado. O Search acompanha o foco sem ler o conteúdo digitado. Componentes com estrutura interna fechada podem não informar qual controle recebeu o foco.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve seu trabalho antes de atualizar em **Settings → About → Check for updates**. A atualização fecha as abas privadas.

### Evidências da Alpha 70

- Antes da correção, o [teste de regressão](https://github.com/hc6q/Search-Win/actions/runs/53329427436) confirmou que o botão recebeu foco na página, mas o Search continuou tratando os atalhos como entrada do editor.
- A [suíte Windows](https://github.com/hc6q/Search-Win/actions/runs/53329747036) passou com 609 asserções de modelo. O teste percorreu dois campos e dois botões com Tab e Shift+Tab, conferiu os comandos em cada parada e verificou a entrega dos atalhos ao editor aninhado. Os cenários de edição privada e de quadros de outra origem também passaram.
- O [instalador](https://github.com/hc6q/Search-Win/actions/runs/53329750539) atualizou a Alpha 69, reabriu a aba e passou nos testes de cancelamento, arraste, reinstalação e preservação da sessão. Os [hashes dos três pacotes](https://github.com/hc6q/Search-Win/actions/runs/53330212428) conferiram após o download. Os dois ZIPs passaram na verificação de integridade. O atualizador reconheceu a versão pública e validou o instalador.
- A [suíte da tag](https://github.com/hc6q/Search-Win/actions/runs/53330367200) passou. Após a publicação, o [teste com alto contraste ativo no Windows](https://github.com/hc6q/Search-Win/actions/runs/53330430570) verificou foco e cores de seleção em Downloads, Favoritos e Histórico. A máquina descartável voltou ao estado inicial de alto contraste. Veja os [casos de borda](https://github.com/hc6q/Search-Win/blob/windows/WINDOWS-EDGE-TESTS.md).

## Alpha 69 · Alto contraste nas listas

Com o alto contraste do Windows ativo, **Downloads, Favoritos e Histórico** passam a usar as cores do sistema para o fundo, o texto e a seleção. O título e o endereço da linha selecionada usam a cor de texto do destaque. As buscas de Favoritos e Histórico também têm nomes acessíveis.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve seu trabalho antes de atualizar em **Settings → About → Check for updates**. A atualização fecha as abas privadas.

### Evidências da Alpha 69

- No [teste entre origens](https://github.com/hc6q/Search-Win/actions/runs/53322131534), Tab levou o foco da página ao editor incorporado e de volta aos controles principais. O editor recebeu Ctrl+B, Ctrl+Y e Ctrl+Shift+V. A troca de atalhos funcionou novamente após Voltar e Avançar. A página com quadro informou pageshow.persisted=false.
- A [suíte Windows](https://github.com/hc6q/Search-Win/actions/runs/53322684573) passou com 609 asserções de modelo. O teste acionou o código de alto contraste com as cores do sistema, verificou as três listas e os nomes dos campos de busca e conferiu os pixels de uma linha selecionada em Downloads. A máquina permaneceu com o tema original. Falta validar a troca de temas no Windows e a leitura pelo Narrador.
- O [instalador](https://github.com/hc6q/Search-Win/actions/runs/53322689965) atualizou a Alpha 68, reabriu a aba e passou nas verificações de cancelamento, arraste, reinstalação e preservação da sessão após desinstalar. Os [hashes](https://github.com/hc6q/Search-Win/actions/runs/53323098016) dos três pacotes conferiram após o download. Os ZIPs passaram no teste de integridade. O atualizador reconheceu a versão pública e validou o instalador.
- A [suíte da tag](https://github.com/hc6q/Search-Win/actions/runs/53323270463) passou. Depois da publicação, o [teste sem quadro](https://github.com/hc6q/Search-Win/actions/runs/53323318142) confirmou que o foco voltou ao corpo da página e que Ctrl+B chegou ao campo após focá-lo novamente. A navegação recriou o documento. A restauração pelo cache de navegação continua pendente. Veja os [casos de borda](https://github.com/hc6q/Search-Win/blob/windows/WINDOWS-EDGE-TESTS.md).

## Alpha 68 · Atalhos nos editores

Ao escrever em uma página, **Ctrl+B**, **Ctrl+Y** e **Ctrl+Shift+V** ficam disponíveis para o editor. Assim, você pode usar negrito, refazer ou colar sem formatação quando o site oferece essas ações. **Ctrl+L** continua levando à barra de endereço.

Fora dos campos de edição, os atalhos padrão continuam abrindo Favoritos, Histórico e Colar e abrir. O Search também deixa os três atalhos com o conteúdo quando o foco está em um quadro incorporado, inclusive de outro domínio. A detecção de foco não lê o conteúdo dos campos.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve seu trabalho antes de atualizar em **Settings → About → Check for updates**. A atualização fecha as abas privadas.

### Evidências da Alpha 68

- A [suíte Windows](https://github.com/hc6q/Search-Win/actions/runs/53315606579) passou com 609 asserções de modelo. Cada um dos três atalhos chegou a um input, uma textarea e um editor contenteditable, sem trocar a aba ou navegar. Ctrl+L levou à barra de endereço. Ao focar um botão da página, o Search voltou a reconhecer seus comandos.
- O [instalador](https://github.com/hc6q/Search-Win/actions/runs/53315610093) atualizou a Alpha 67 e restaurou a aba. Arraste, cancelamento, reinstalação e preservação da sessão após desinstalar passaram no Windows. Os [hashes](https://github.com/hc6q/Search-Win/actions/runs/53315980836) dos três pacotes conferiram após baixar o rascunho. Os dois ZIPs passaram no teste de integridade e o atualizador reconheceu a versão publicada e validou o instalador.
- A [suíte da tag](https://github.com/hc6q/Search-Win/actions/runs/53316101334) passou. Depois da publicação, o [teste em aba privada](https://github.com/hc6q/Search-Win/actions/runs/53316147752) aplicou, desfez e refez negrito pelo teclado e conferiu a barra de endereço. Veja os [limites dos testes](https://github.com/hc6q/Search-Win/blob/windows/WINDOWS-EDGE-TESTS.md).

## Alpha 67 · Teclado e contraste

O painel de downloads mantém o arquivo selecionado e o foco ao atualizar a lista. Se restar um arquivo pausado depois de usar **Resume…**, o foco acompanha o botão **Resume**. Com o botão em foco, use Enter ou Espaço para abrir o menu, as setas para escolher um arquivo e Esc para cancelar.

As listas de downloads, favoritos e histórico ganharam um contorno arredondado para indicar a linha em foco. Os caminhos e outros textos secundários ficaram mais escuros no tema claro.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve seu trabalho antes de atualizar em **Settings → About → Check for updates**. A atualização fecha as abas privadas.

### Evidências da Alpha 67

- A [suíte do Windows](https://github.com/hc6q/Search-Win/actions/runs/53308794690) passou com 609 asserções de modelo. O teste confirmou a seleção e o foco após recriar a lista. Tab e Shift+Tab alternaram entre Clear list e In progress. Enter abriu o painel na aba correta. Esc fechou o submenu sem retomar arquivos. A seleção por teclado retomou o segundo arquivo e manteve o foco no botão do primeiro.
- O contraste calculado do texto secundário sobre fundo normal e selecionado foi de 5,49 e 4,77 no tema claro, e 5,62 e 4,54 no escuro. São medições das cores configuradas para as listas.
- O [instalador](https://github.com/hc6q/Search-Win/actions/runs/53308798328) atualizou a Alpha 66, restaurou a sessão e passou nas verificações de cancelamento, arraste, reinstalação e desinstalação. Os [hashes](https://github.com/hc6q/Search-Win/actions/runs/53309192336) conferiram após baixar os três pacotes. O atualizador reconheceu a versão pública e validou o instalador.
- O [laboratório do Windows](https://github.com/hc6q/Search-Win/actions/runs/53308356481) verificou os dez rascunhos após seis ciclos de abertura e fechamento de uma aba animada. O teste usou a revisão anterior ao ajuste visual. Consulte as medições e os [casos de borda](https://github.com/hc6q/Search-Win/blob/windows/WINDOWS-EDGE-TESTS.md) para os limites.
- A [suíte da tag](https://github.com/hc6q/Search-Win/actions/runs/53309327036) passou novamente. Depois da publicação, o [Windows UI Automation](https://github.com/hc6q/Search-Win/actions/runs/53309395611) encontrou os quatro botões em foco, inclusive o nome do arquivo restante após a retomada. Falta confirmar a leitura com o Narrador.

## Alpha 66 · Retomada de downloads

Se uma transferência parar e o WebView2 permitir a retomada, abra **Downloads → Resume**. O botão aparece mesmo sem outros downloads ativos. Passe o mouse sobre ele para ver o nome do arquivo. Se houver várias transferências disponíveis, escolha o arquivo no menu **Resume…**.

Mantenha a aba de origem aberta. A retomada depende do servidor e do WebView2 e não persiste depois de reiniciar o navegador. O painel separa as transferências por perfil e modo privado.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve seu trabalho antes de atualizar em **Settings → About → Check for updates**. A atualização fecha as abas privadas.

### Evidências da Alpha 66

- O [primeiro teste](https://github.com/hc6q/Search-Win/actions/runs/53295160777) encontrou “In progress” e “Resume” para um único arquivo interrompido. O Search agora descarta notificações duplicadas da mesma aba ao comparar URL e destino. Downloads da mesma URL em caminhos diferentes continuam independentes.
- A [suíte Windows](https://github.com/hc6q/Search-Win/actions/runs/53295459880) passou com 609 asserções de modelo. Após duas interrupções locais, o teste acionou o botão Resume do Search sem outras transferências ativas. Os pedidos Range começaram em 1 MiB e 2 MiB. Os 3.145.801 bytes conferiram, houve uma entrada de histórico e o botão desapareceu.
- O [instalador](https://github.com/hc6q/Search-Win/actions/runs/53295465106) passou na atualização desde a Alpha 65, restauração da aba, cancelamento, arraste, reinstalação e preservação da sessão após desinstalar. Os [hashes dos pacotes](https://github.com/hc6q/Search-Win/actions/runs/53295855088) conferiram também após baixar os arquivos do rascunho. O atualizador reconheceu a versão publicada e validou o instalador.
- A [suíte da tag publicada](https://github.com/hc6q/Search-Win/actions/runs/53295966415) passou. Em seguida, a [suíte ampliada](https://github.com/hc6q/Search-Win/actions/runs/53297627239) verificou a ausência dos controles de retomada normais no painel privado e o cancelamento de uma sobrescrita na janela nativa. Os arquivos e o histórico permaneceram intactos. Veja os [limites dos testes](https://github.com/hc6q/Search-Win/blob/windows/WINDOWS-EDGE-TESTS.md).

### Testes posteriores à Alpha 66

- [Retomada seletiva no Windows](https://github.com/hc6q/Search-Win/actions/runs/53302333656) · O submenu retomou o segundo arquivo enquanto o primeiro permaneceu pausado. Os dois arquivos de 65.536 bytes conferiram. O histórico não mudou. O painel normal do perfil de origem e o painel privado de outro perfil ocultaram os controles da transferência privada. A suíte passou com 609 asserções de modelo.
- [CPU e memória](https://github.com/hc6q/Search-Win/actions/runs/53301785553) · Em três ciclos com dez abas locais, a memória residente caiu com nove suspensas. A CPU não apresentou tendência consistente. Os dez rascunhos foram preservados em cada ciclo. O Windows disponibilizou somente en-US para entrada de texto.
- As mudanças desta rodada são exclusivas dos testes SMOKE e LAB. A versão publicada permanece a Alpha 66.

## Alpha 65 · Painel de downloads

Ao escolher **Downloads → In progress**, o Search aguarda a transferência de foco para a aba do arquivo antes de abrir o painel do WebView2. Isso corrige o fechamento imediato do painel durante a troca de aba. Se você mudar de aba ou o download terminar nesse intervalo, o painel não aparece sobre outra página.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve seu trabalho antes de atualizar em **Settings → About → Check for updates**. A atualização fecha as abas privadas.

### Evidências da Alpha 65

- No [diagnóstico](https://github.com/hc6q/Search-Win/actions/runs/53282726454), o painel informou que estava aberto e voltou a fechar mesmo com a janela ativa. Na [execução corrigida](https://github.com/hc6q/Search-Win/actions/runs/53283073904), a automação do Windows encontrou e acionou os botões de pausa e retomada sem reabrir o painel por código.
- A [suíte Windows](https://github.com/hc6q/Search-Win/actions/runs/53283493733) verificou o estado das transferências, os bytes dos arquivos e as entradas de histórico. O cenário usa dois downloads de 64 KiB da mesma URL para caminhos diferentes em um perfil descartável.
- O [instalador](https://github.com/hc6q/Search-Win/actions/runs/53283496910) atualizou a Alpha 64 e verificou a restauração dos painéis. Os testes de HTTPS compararam os cookies recebidos em oito requisições locais. Os resultados se limitam ao ambiente testado. Consulte os [casos de borda](https://github.com/hc6q/Search-Win/blob/windows/WINDOWS-EDGE-TESTS.md).
- Os [hashes SHA-256](https://github.com/hc6q/Search-Win/actions/runs/53283862457) conferiram após o download dos três pacotes. Os ZIPs passaram na verificação de integridade e o atualizador reconheceu a versão e validou o instalador. A [suíte da tag publicada](https://github.com/hc6q/Search-Win/actions/runs/53283971667) passou com 609 asserções de modelo e verificações de interface.
- Após a publicação, o [teste da barra de endereço](https://github.com/hc6q/Search-Win/actions/runs/53284646948) confirmou a entrada de caracteres japoneses, chineses e coreanos, a preservação do rascunho com Esc e a substituição de texto ao lado de um emoji. Ele cobre caracteres já confirmados pelo IME.

### Downloads após a Alpha 65

- [Abertura do painel](https://github.com/hc6q/Search-Win/actions/runs/53288639519) · Trocar de aba ou concluir a última transferência antes da verificação impediu a abertura do painel. O teste de conclusão controlou a ordem dos eventos.
- [Duas interrupções](https://github.com/hc6q/Search-Win/actions/runs/53288707700) · O servidor local registrou pedidos de retomada após 1 MiB e 2 MiB. Os 3.145.801 bytes conferiram e o histórico teve uma entrada. A segunda interrupção exigiu uma chamada a Resume() pelo teste.
- [Nome já existente](https://github.com/hc6q/Search-Win/actions/runs/53288783407) · Com salvamento automático em pasta temporária, o WebView2 preservou fixture.txt e criou fixture (1).txt. A suíte passou com 609 asserções de modelo e verificações de interface. A versão publicada permanece a Alpha 65.

## Alpha 64 · Menu de texto selecionado

Selecione texto em uma página e clique com o botão direito. **Pesquisar** usa o buscador padrão. **Pesquisar com** permite escolher outro buscador sem alterar a preferência. O resultado abre em uma nova aba e preserva o modo privado.

O menu inclui **Copiar**, **Ir ao endereço da web**, **Copiar link para destacar**, **Imprimir…** e **Inspecionar elemento**. A ação de abrir endereço só fica disponível para endereços web reconhecidos. O destaque depende do conteúdo e do WebView2. As opções de extensões variam conforme a instalação e o perfil. Campos editáveis e o modo de alto contraste mantêm seus menus anteriores.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve seu trabalho antes de atualizar em **Settings → About → Check for updates**. A atualização fecha as abas privadas.

### Evidências da Alpha 64

- A [suíte Windows](https://github.com/hc6q/Search-Win/actions/runs/53255105294) passou com 609 asserções de modelo e testes no WebView2. O menu abriu sobre uma frase e uma URL. A ação de abrir endereço ficou desabilitada na frase e habilitada na URL. O teste verificou também as opções de busca, cópia, destaque, impressão e inspeção. O [artefato de interface](https://github.com/hc6q/Search-Win/actions/runs/53255105294/artifacts/18447794787) inclui a captura menu-selection.png.
- Os testes de modelo cobrem IPv6, endereços com credenciais, esquemas bloqueados, caracteres reservados nas consultas e links de destaque. A suíte não enviou consultas para buscadores públicos nem imprimiu documentos. A disponibilidade de destaque e a resolução do trecho na página de destino dependem do site e do runtime.
- O [instalador](https://github.com/hc6q/Search-Win/actions/runs/53255108293) atualizou a Alpha 63 e recuperou a sessão. Passaram também reinstalação, arraste, cancelamento e recuperação dos painéis após E_ABORT simulado.
- Os [hashes SHA-256](https://github.com/hc6q/Search-Win/actions/runs/53255449383) conferiram após o download do instalador e dos dois ZIPs. O atualizador reconheceu a publicação e validou o instalador. A [suíte da tag](https://github.com/hc6q/Search-Win/actions/runs/53270085457) também passou.

### Validação após a publicação

- [Reabertura com Ctrl+Shift+T](https://github.com/hc6q/Search-Win/actions/runs/53270156491) · Após dois cancelamentos simulados e o fechamento do painel central, a aba reabriu sem recarregar as vizinhas. A sessão salva contém uma única ocorrência da aba restaurada, selecionada.
- [Composição de texto](https://github.com/hc6q/Search-Win/actions/runs/53270213402) · O WebView2 recebeu e confirmou texto em japonês, chinês e coreano junto a um emoji. A simulação cobre o campo da página. A janela de candidatos do Windows e a barra de endereço exigem testes próprios.

### Cookies e cancelamento de composição

- [Cookies em origens HTTPS virtuais](https://github.com/hc6q/Search-Win/actions/runs/53276306659) · No perfil descartável, o iframe de terceiros só leu o cookie SameSite=None com Secure. Strict e Lax ficaram visíveis apenas na mesma origem. HttpOnly ficou oculto nos dois casos. Essa medição cobre document.cookie, sem tráfego TLS externo.
- [Cancelamento de composição](https://github.com/hc6q/Search-Win/actions/runs/53276348616) · Cancelar a digitação simulada em japonês, chinês e coreano preservou o emoji e restaurou o cursor. A composição seguinte foi confirmada nos três casos. A suíte do Windows passou com 609 asserções de modelo.

## Alpha 63 · Zoom por aba

Ao ampliar, reduzir ou voltar a 100% com Ctrl+0, o Search agora registra o zoom na aba assim que aplica o comando. Isso evita perder a escala ao restaurar uma sessão quando o WebView2 não envia a notificação de mudança.

A escala acompanha cada aba salva. Abas privadas continuam fora da restauração.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve seu trabalho antes de atualizar em **Settings → About → Check for updates**. A atualização fecha as abas privadas.

### Evidências da Alpha 63

- A [verificação anterior](https://github.com/hc6q/Search-Win/actions/runs/53241620878) falhou ao comparar o zoom do WebView2 e da aba em 25%. A [suíte corrigida](https://github.com/hc6q/Search-Win/actions/runs/53241977356) passou com 595 asserções de modelo e testes de interface. Os comandos sincronizaram 25%, 200%, 500%, o retorno a 100% e os passos de 10 pontos percentuais.
- Ao interromper a primeira gravação da sessão, o teste recuperou o zoom de 225% de uma aba fixada. Durante a substituição de uma gravação existente, recuperou os 175% anteriores. A aba ativa permaneceu em 100%. O teste de recuperação examina o estado salvo separadamente dos comandos.
- O [instalador](https://github.com/hc6q/Search-Win/actions/runs/53241981327) atualizou a Alpha 62 e reabriu três painéis com a seleção e os divisores preservados. Reinstalação, arraste, cancelamento e preservação da sessão também passaram. Os [hashes](https://github.com/hc6q/Search-Win/actions/runs/53242309284) cobrem o instalador e os dois ZIPs.
- Após o download, os três hashes SHA-256 conferiram e os dois ZIPs passaram na verificação de integridade. O código do atualizador identificou a Alpha 63 no feed público e validou o instalador. Consulte os [casos de borda](https://github.com/hc6q/Search-Win/blob/windows/WINDOWS-EDGE-TESTS.md).
- A [tag publicada](https://github.com/hc6q/Search-Win/actions/runs/53242464694) passou. Depois da publicação, o [teste de busca](https://github.com/hc6q/Search-Win/actions/runs/53242809144) encontrou duas ocorrências acentuadas, avançou e voltou à inicial com F3. O termo ausente retornou contagem e índice iguais a zero. Essa ampliação de cobertura não alterou o executável.

### Validação posterior à Alpha 63

- [Atualização e recuperação dos painéis](https://github.com/hc6q/Search-Win/actions/runs/53246133312) · Após atualizar da Alpha 62 para a 63, o teste reabriu uma cópia da sessão com dois cancelamentos simulados. Os painéis fizeram 2, 2 e 1 tentativas. A seleção, os divisores, o pin, o áudio silenciado e a aba em segundo plano foram preservados. A causa do E_ABORT espontâneo continua em aberto.
- [Downloads simultâneos](https://github.com/hc6q/Search-Win/actions/runs/53246203039) · Dois arquivos da mesma URL local chegaram a destinos diferentes. A segunda transferência terminou primeiro. O Search manteve a primeira ativa e registrou cada arquivo uma vez. A suíte de modelo passou com 595 asserções.
- [Recuperação manual](https://github.com/hc6q/Search-Win/actions/runs/53251888494) · Em outra cópia da sessão atualizada, o painel central recebeu dois E_ABORT simulados. O botão de nova tentativa recuperou a página na terceira tentativa, sem recarregar os vizinhos. O teste preservou a seleção e os divisores.
- [Seletor do Windows](https://github.com/hc6q/Search-Win/actions/runs/53251943761) · O diálogo aceitou o nome explícito de um CSV em um campo com filtro .txt. A página recebeu o nome e o tamanho corretos sem exposição do caminho real no valor do campo.
- [Painel de downloads](https://github.com/hc6q/Search-Win/actions/runs/53252016134) · O botão “In progress” abriu o diálogo da aba de origem. Pausa e retomada pela API do WebView2 mantiveram o histórico e os dois arquivos íntegros. A suíte de modelo passou com 595 asserções.
- Essas mudanças cobrem testes e documentação. A versão distribuída permanece a Alpha 63.

### Fechamento de painel e busca na página

- [Atualização e fechamento](https://github.com/hc6q/Search-Win/actions/runs/53252820654) · Uma cópia da sessão atualizada da Alpha 62 para a 63 recebeu dois E_ABORT simulados no painel central. Com o aviso visível, o teste acionou o comando de Ctrl+W. O foco passou para o painel esquerdo. Os dois documentos mantiveram o estado JavaScript e ocuparam metade da área cada, descontado o divisor. A leitura do arquivo salvo confirmou a divisão em 50/50, a seleção, o pin, o áudio silenciado e a aba em segundo plano.
- [Busca no Windows](https://github.com/hc6q/Search-Win/actions/runs/53252893195) · O comando de Ctrl+F abriu o diálogo com foco no campo. Cancelar preservou a aba. Confirmar “órbita42” com espaços nas extremidades encontrou duas ocorrências. F3 avançou e voltou à inicial. O termo ausente retornou zero resultados. A suíte de modelo passou com 595 asserções.

Os testes usam dados sintéticos e acionam comandos por código. A causa do E_ABORT espontâneo e os conflitos de teclado físico com páginas continuam em aberto. As mudanças se limitam aos testes e à documentação.

## Alpha 62 · Downloads retomados

Corrigimos um caso em que o Search continuava indicando um download em andamento depois de receber o arquivo inteiro. Isso podia provocar um aviso ao fechar a janela e impedir uma atualização. Quando o WebView2 anuncia novamente a mesma transferência durante a retomada, o Search agora registra a conclusão uma única vez.

A retomada depende do servidor e do WebView2. Arquivos interrompidos antes desta versão não são recuperados retroativamente.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve seu trabalho antes de atualizar em **Settings → About → Check for updates**. A atualização fecha as abas privadas.

### Evidências da Alpha 62

- O [diagnóstico](https://github.com/hc6q/Search-Win/actions/runs/53240753159) mostrou dois inícios e uma única conclusão. A [suíte Windows](https://github.com/hc6q/Search-Win/actions/runs/53241108781) passou com 595 asserções de modelo e verificações no WebView2. O servidor local interrompeu o envio após 1 MiB. A segunda requisição retomou desse ponto, sem intervenção. Os 3.145.801 bytes conferiram, com uma entrada no histórico e nenhuma transferência pendente.
- Os [testes de popup](https://github.com/hc6q/Search-Win/actions/runs/53239968636) confirmaram que o cancelamento durante a abertura não repetiu o pedido nem invalidou a aba de origem. O [instalador](https://github.com/hc6q/Search-Win/actions/runs/53241112371) atualizou a Alpha 61 com três painéis renderizados, uma aba em segundo plano, divisores, seleção, pin e áudio silenciado preservados. Passaram também reinstalação, arraste, cancelamento e preservação da sessão na desinstalação. O perfil era sintético. A origem do E_ABORT no computador do usuário continua indeterminada.
- Os [hashes dos pacotes](https://github.com/hc6q/Search-Win/actions/runs/53241430812) conferiram após download. Os dois ZIPs passaram na verificação de integridade e contêm os quatro pesos da Inter. O atualizador identificou a pré-release e validou o instalador. Consulte os [casos de borda](https://github.com/hc6q/Search-Win/blob/windows/WINDOWS-EDGE-TESTS.md).
- A [suíte da tag publicada](https://github.com/hc6q/Search-Win/actions/runs/53241581229) passou. Um [teste adicional](https://github.com/hc6q/Search-Win/actions/runs/53241620878) detectou divergência entre o zoom aplicado e o valor guardado na aba.

## Alpha 61 · Recuperação de abas interrompidas

Quando o WebView2 cancela a inicialização de uma aba comum com E_ABORT, o Search tenta abri-la mais uma vez. Se o cancelamento persistir, a aba oferece **Tentar novamente**. Também é possível pressionar **Ctrl+R** ou digitar outro endereço.

O Search não repete automaticamente uma solicitação de popup cancelada. Falhas de instalação do Runtime e outros erros continuam separados desse tratamento.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve seu trabalho antes de atualizar em **Settings → About → Check for updates**. A atualização fecha as abas privadas.

### Evidências da Alpha 61

- A [suíte do Windows](https://github.com/hc6q/Search-Win/actions/runs/53203593993) passou com 595 asserções e verificações de interface. A injeção de E_ABORT antes de criar o controlador cobriu falha transitória, cancelamento repetido, recuperação manual e fechamento durante a espera.
- O [teste do instalador](https://github.com/hc6q/Search-Win/actions/runs/53203598313) atualizou a Alpha 60, reabriu o Search com a aba salva e verificou reinstalação, cancelamento, arraste e preservação de sessão após desinstalação. Esse teste e a simulação do cancelamento são independentes. A causa do aviso no computador do usuário permanece indeterminada.
- A [rodada de rede](https://github.com/hc6q/Search-Win/actions/runs/53203088243) confirmou troca de service worker, remoção do registro e cookies entre origens locais. Consulte os [casos de borda](https://github.com/hc6q/Search-Win/blob/windows/WINDOWS-EDGE-TESTS.md).
- O [teste de troca rápida](https://github.com/hc6q/Search-Win/actions/runs/53233711921) preservou a aba em primeiro plano e o novo endereço digitado durante a recuperação. Os [hashes dos três pacotes](https://github.com/hc6q/Search-Win/actions/runs/53233723200) conferem após download. O atualizador reconheceu a publicação e validou o instalador.
- A [tag publicada](https://github.com/hc6q/Search-Win/actions/runs/53234037358) passou. O [teste posterior](https://github.com/hc6q/Search-Win/actions/runs/53234106864) interrompeu duas abas após a configuração dos controladores, verificou o descarte das instâncias antigas, a recuperação dos scripts e a preservação da aba selecionada.

## Alpha 60 · Domínios nas sugestões de abas

Ao procurar uma aba aberta com domínio internacionalizado, o Search mostra o endereço do host em Punycode ao lado de **Switch to Tab**. Assim, um título escolhido pelo site não esconde o domínio de destino. A seleção continua abrindo a mesma aba.

A validação incluiu navegação pelo histórico de formulários e redirecionamentos HTTP 303, 307 e 308 entre origens locais.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve seu trabalho antes de atualizar em **Settings → About → Check for updates**. A atualização fecha as abas privadas.

### Evidências da Alpha 60

- O [teste de histórico no Windows](https://github.com/hc6q/Search-Win/actions/runs/53202201999) voltou e avançou para uma resposta POST sem novo envio. Na troca de origem, o 303 converteu a requisição em GET e os 307 e 308 preservaram o método e o corpo. O host de destino não recebeu o cookie do host inicial.
- A [suíte da Alpha 60](https://github.com/hc6q/Search-Win/actions/runs/53202535831) passou com 595 asserções de modelo e os testes de interface. A sugestão de aba mostrou o domínio ASCII para um nome com letras latinas e cirílicas. O teste verifica a apresentação do host, sem classificar o site como seguro.
- O [instalador](https://github.com/hc6q/Search-Win/actions/runs/53202540030) passou na atualização da Alpha 59, restauração da aba, reinstalação, cancelamento, arraste e desinstalação com preservação de sessão.
- Os [pacotes](https://github.com/hc6q/Search-Win/actions/runs/53202958916) foram verificados após download. A [tag publicada](https://github.com/hc6q/Search-Win/actions/runs/53203076907) passou nos testes.

## Alpha 59 · Confirmação de reenvio

Ao recarregar uma página que reenviaria um formulário por POST, o Search pede confirmação. **Cancel** mantém a página sem repetir a solicitação. **Continue** permite um novo envio. A verificação usa o método e o endereço de destino, sem copiar os campos do formulário.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve seu trabalho antes de atualizar em **Settings → About → Check for updates**. A atualização fecha as abas privadas.

### Evidências da Alpha 59

- [Antes da correção](https://github.com/hc6q/Search-Win/actions/runs/53199389059), Ctrl+R repetiu o POST automaticamente. [Na execução do Windows](https://github.com/hc6q/Search-Win/actions/runs/53199873986), cancelar preservou a página sem novo POST. Confirmar enviou uma única cópia. Passaram as 579 asserções do modelo e a suíte de interface.
- Após encerrar o processo durante a gravação, o [teste de reinício](https://github.com/hc6q/Search-Win/actions/runs/53199158994) recuperou a sessão temporária quando ainda não havia arquivo principal e preservou a sessão confirmada quando ela já existia. O teste também verificou a exibição de IDN na barra e a leitura do fim de um arquivo de 256 MiB e 17 bytes.
- [Rede e isolamento](https://github.com/hc6q/Search-Win/actions/runs/53199303146) passaram com cache 304, transferência truncada, intervalo 206 explícito, CORS e HttpOnly. O [relatório de casos de borda](https://github.com/hc6q/Search-Win/blob/windows/WINDOWS-EDGE-TESTS.md) registra os limites de cada cenário.
- O [instalador](https://github.com/hc6q/Search-Win/actions/runs/53199878476) atualizou a Alpha 58 e reabriu a aba. Reinstalação, desinstalação com preservação de sessão, cancelamento e instalação por arraste passaram.
- Os [hashes](https://github.com/hc6q/Search-Win/actions/runs/53200257748) foram conferidos no GitHub e após download. O atualizador reconheceu o feed público e validou o executável. A [tag publicada](https://github.com/hc6q/Search-Win/actions/runs/53200415092) também passou.
- [Após a publicação](https://github.com/hc6q/Search-Win/actions/runs/53200795018), o teste de duas janelas confirmou a seleção de cada aba após a recuperação. HTTP 307 e 308 mantiveram o método POST e o corpo sintético. Só os testes mudaram nessa etapa.

## Alpha 58 · Privacidade na barra de endereço

A barra agora rejeita entradas como `usuário:senha@host` sem protocolo antes que virem uma pesquisa. A correção cobre a resolução de endereços digitados, inclusive com porta ou senha contendo espaços. Endereços HTTP e HTTPS com credenciais explícitas continuam bloqueados.

Se um site entrar em um ciclo de redirecionamentos e atingir o limite do WebView2, o Search mostra uma mensagem de erro com opção de tentar novamente. Uma resposta 204 preserva a página aberta.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve seu trabalho antes de atualizar em **Settings → About → Check for updates**. A atualização fecha as abas privadas.

[Resultados e limites dos testes](https://github.com/hc6q/Search-Win/actions/runs/53197650001)

### Evidências da Alpha 58

- [Modelo e interface no Windows](https://github.com/hc6q/Search-Win/actions/runs/53196955469) em `c075be6`. Passaram 579 asserções, incluindo a regressão de credenciais. O teste do WebView2 confirmou a mensagem de erro do loop, a preservação da página após 204 e o isolamento privado de cookies e armazenamento.
- O [instalador](https://github.com/hc6q/Search-Win/actions/runs/53196958808) passou na atualização da Alpha 57 com restauração da aba, reinstalação, desinstalação com sessão preservada, cancelamento e arraste. Os [hashes](https://github.com/hc6q/Search-Win/actions/runs/53197280066) foram verificados no GitHub e após download. Os dois ZIPs passaram no teste de integridade e incluem os quatro pesos originais da Inter.
- A [matriz de casos de borda](https://github.com/hc6q/Search-Win/blob/windows/WINDOWS-EDGE-TESTS.md) separa a cobertura das 12 áreas, as medições e as lacunas.
- O [teste adicional](https://github.com/hc6q/Search-Win/actions/runs/53197650001) confirmou recarga automática após queda do renderizador, recuperação da rede e bloqueio de dois certificados autoassinados. Como ambos foram classificados como inválidos, falta isolar expiração com uma cadeia confiável. O atualizador reconheceu o feed público e validou o executável.
- A [tag publicada](https://github.com/hc6q/Search-Win/actions/runs/53197965921) passou. Na [rodada posterior](https://github.com/hc6q/Search-Win/actions/runs/53198349802), o WebView2 bloqueou redirecionamentos para javascript e data. O último estado de uma rajada de 250 chamadas a pushState foi o de número 200. Com chamadas espaçadas, a aba chegou à 250ª e navegou corretamente pelo fim do histórico.

## Alpha 57 · Duplo clique na barra superior

Dê dois cliques na área livre ao lado das abas para maximizar a janela. Repita para voltar ao tamanho e à posição anteriores. O arraste começa quando o ponteiro ultrapassa a distância definida pelo Windows. Para ocultar as barras e entrar em tela cheia, use **F11**.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve seu trabalho antes de atualizar em **Settings → About → Check for updates**. A atualização fecha as abas privadas.

### Evidências da Alpha 57

- A [execução no Windows](https://github.com/hc6q/Search-Win/actions/runs/53194789973) passou com 501 verificações e testes de interface em `425951b`. O teste enviou mensagens de clique e duplo clique à área livre da faixa de abas com os controles à esquerda e à direita. A janela maximizou e recuperou as dimensões e a posição originais sem entrar no modo F11. Não houve teste físico de toque ou arraste da janela.
- O [instalador](https://github.com/hc6q/Search-Win/actions/runs/53194795718) passou nos testes de atualização da Alpha 56 com restauração da aba, reinstalação, desinstalação com preservação da sessão, cancelamento e instalação por arraste.
- Os [hashes dos pacotes](https://github.com/hc6q/Search-Win/actions/runs/53195130535) conferem no GitHub e após o download. Ambos os ZIPs passaram na verificação de integridade e contêm os quatro pesos originais da Inter. O atualizador reconheceu a Alpha 57 no feed público e validou o instalador.
- A [execução da tag publicada](https://github.com/hc6q/Search-Win/actions/runs/53195235767) também passou.

### Seleção de vários arquivos

Depois da publicação, o [teste em `8f4297b`](https://github.com/hc6q/Search-Win/actions/runs/53195245735) selecionou dois arquivos pelo diálogo do Windows, incluindo um nome com espaço. Ao reabrir o seletor e cancelar, o WebView2 disparou o evento de cancelamento e manteve os nomes e tamanhos dos dois anexos no formulário local. Nenhum arquivo foi enviado pela rede. A alteração ficou restrita aos testes.

## Alpha 56 · Impressão pelo Windows

Em uma página web, abra **File → Print via Windows…** para escolher a impressora e ajustar as opções no diálogo do sistema. **Ctrl+P** continua abrindo a prévia de impressão do navegador. **Export as PDF…** continua disponível no mesmo menu.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve seu trabalho antes de atualizar em **Settings → About → Check for updates**. A atualização fecha as abas privadas.

### Evidências da Alpha 56

- Os [testes no Windows e WebView2](https://github.com/hc6q/Search-Win/actions/runs/53190907652) passaram com 501 verificações em `db11c0f`. Em um formulário HTTPS local, cancelar a seleção manteve o campo vazio. Ao reabrir o seletor e escolher o arquivo de teste, o formulário recebeu o nome e o tamanho esperados. Nenhum arquivo foi enviado pela rede.
- O novo comando abriu o diálogo de impressão do Windows. Cancelar preservou a aba e o endereço original. O teste separado de PDF também passou. Não houve impressão física.
- O [instalador](https://github.com/hc6q/Search-Win/actions/runs/53190952025) passou na atualização da Alpha 55 com reabertura e restauração da aba, reinstalação, arraste, cancelamento e preservação da sessão após desinstalação.
- Os [hashes dos pacotes](https://github.com/hc6q/Search-Win/actions/runs/53193852609) foram conferidos no GitHub e após download. Os dois ZIPs passaram no teste de integridade e contêm os quatro pesos originais da Inter. O código do atualizador detectou a versão no feed público e validou o instalador.
- A [execução da tag publicada](https://github.com/hc6q/Search-Win/actions/runs/53194014600) também passou.

### Teclado e vídeo

Após a publicação, o [teste em `8d53a3b`](https://github.com/hc6q/Search-Win/actions/runs/53193970943) usou `SendKeys` no Windows com o player em foco. Esc encerrou a tela cheia do vídeo e preservou o F11 quando o navegador já estava nesse modo. O teste confirmou o retorno às dimensões originais sem chamar diretamente o comando do Search. A entrada foi simulada pelo sistema, sem teclado físico.

## Alpha 55 · Vídeo em tela cheia

- Esc sai do player. Se você já estava em tela cheia com F11, o navegador continua nesse modo.
- Ao mudar de aba ou fechar a aba do vídeo, o Search restaura o estado anterior da janela. A nova aba não herda a tela cheia do player.
- Uma solicitação de tela cheia de uma página em segundo plano não toma o controle da janela ativa.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve o trabalho antes de atualizar em **Settings → About → Check for updates**. A atualização fecha as abas privadas.

### Evidências da Alpha 55

- A [execução no Windows](https://github.com/hc6q/Search-Win/actions/runs/53185555357) passou com 501 verificações em `5440716`. O vídeo local gerado por canvas entrou e saiu duas vezes da tela cheia pela API da página. O comando de Esc do Search encerrou o modo do player e manteve F11 quando o navegador já estava em tela cheia. A troca para Configurações e o retorno à página preservaram o WebView2, a posição e as dimensões da janela e da área web.
- O teste acionou o comando de Esc pelo código do navegador. Não testou uma tecla física, DRM ou dois monitores. A máquina tinha uma tela a 96 DPI. As verificações de geometria da janela normal e maximizada também passaram.
- O [instalador](https://github.com/hc6q/Search-Win/actions/runs/53185573698) passou na atualização da Alpha 54 com reabertura e restauração da aba, reinstalação, arraste, cancelamento e preservação da sessão após desinstalação.
- [Pacotes e hashes](https://github.com/hc6q/Search-Win/actions/runs/53185866152) conferidos no GitHub e após download. Os ZIPs passaram no teste de integridade e contêm os quatro pesos originais da Inter. O código do atualizador detectou a versão no feed público e validou o SHA-256 do instalador.
- A [execução da tag publicada](https://github.com/hc6q/Search-Win/actions/runs/53186019020) também passou.

### Seletor nativo de arquivos

Depois da revisão da Alpha 55, o [teste no Windows em `70f46ce`](https://github.com/hc6q/Search-Win/actions/runs/53185814407) executou o comando Ctrl+O. Cancelar preservou o endereço atual. O seletor nativo abriu o arquivo temporário “Seleção de arquivo.html” e o WebView2 exibiu o título e o caminho esperados. O teste usou apenas a janela de diálogo do processo de teste. O seletor de upload de um formulário web é um fluxo separado.

## Alpha 54 · Reinício individual de extensões

Em **Extensions → escolha a extensão → Restart extension…**, você pode reiniciar uma extensão ativa sem fechar o navegador. O comando atua apenas no perfil atual e mantém a instalação, o atalho e a fixação na barra.

Salve suas edições antes de confirmar. O Search fecha os painéis e as opções dessa extensão em todas as janelas do perfil. Se ainda aparecerem valores antigos após importar preferências, use o reinício e reabra o painel.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve seu trabalho antes de atualizar em **Settings → About → Check for updates**. A atualização do navegador fecha as abas privadas.

### Evidências da Alpha 54

- O [teste no Windows](https://github.com/hc6q/Search-Win/actions/runs/53177238588) passou com 501 verificações em `4900db7`. O Search restaurou o brilho de 105 para 90 e manteve o contraste em 115 no Dark Reader 4.9.138. Após desativar e reativar a extensão, o teste confirmou os valores em `chrome.storage.sync` e leu os controles do painel reaberto, que exibiram `-10` e `+15`. A restauração nativa do uBlock Origin Lite também passou.
- O teste usou um perfil descartável. Não validou a reinicialização completa do Windows, a sincronização em nuvem ou a compatibilidade universal com outras extensões. Reiniciar é opcional e pode descartar edições ainda abertas.
- O [instalador](https://github.com/hc6q/Search-Win/actions/runs/53177285302) passou na atualização da Alpha 53 com reabertura e restauração da aba, reinstalação, arraste, cancelamento e preservação da sessão após desinstalação.
- Os [pacotes e hashes](https://github.com/hc6q/Search-Win/actions/runs/53177585704) foram conferidos no GitHub e após download. Os dois ZIPs passaram no teste de integridade e incluem os quatro pesos originais da Inter. O atualizador reconheceu a versão no feed público e validou o instalador.

- A [execução da tag publicada](https://github.com/hc6q/Search-Win/actions/runs/53177760683) também passou.

### Testes adicionais na branch windows

O [teste de falhas persistentes](https://github.com/hc6q/Search-Win/actions/runs/53177360218) confirmou que a leitura da ação para após três novas tentativas, conserva o último contador válido e cancela a nova tentativa pendente ao fechar o painel.

O [teste de vídeo no WebView2](https://github.com/hc6q/Search-Win/actions/runs/53178126301) reproduziu um fluxo local sem áudio gerado por canvas. Após dois ciclos de `requestFullscreen()` e `exitFullscreen()`, a janela recuperou seu estado e a janela e a área web recuperaram suas dimensões e posições. O ambiente tinha uma tela a 96 DPI. O teste não cobre DRM, troca de monitor nem comparação de pixels. A [primeira execução](https://github.com/hc6q/Search-Win/actions/runs/53177852111) tentou inserir o vídeo durante uma navegação ainda em andamento. O teste agora aguarda o evento de conclusão com o identificador correspondente.

## Alpha 53 · Recuperação dos indicadores de extensões

Quando uma troca de página interrompe a leitura de uma extensão, o Search mantém os últimos dados válidos e tenta recuperar o título, o contador e o painel sem exigir que você feche a janela. Há até três novas tentativas com intervalos crescentes. A consulta para ao fechar o painel ou mudar de aba.

O suporte por aba depende das permissões da extensão e das APIs do WebView2. Endereços ambíguos continuam usando a ação geral. O uBlock Origin Lite mantém sua integração específica.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve seu trabalho antes de atualizar em **Settings → About → Check for updates**. As abas privadas serão fechadas.

### Evidências da Alpha 53

- [Windows e WebView2](https://github.com/hc6q/Search-Win/actions/runs/53169901461) passaram com 501 verificações em `8f37e32`. Uma extensão de teste mudou de painel, definiu o contador em 23 e alterou o título de uma aba. Após uma falha de leitura simulada, a mesma janela exibiu o painel e os indicadores esperados. A desativação fechou o painel e limpou o contador. A reativação permitiu reabrir o painel com o contador correto.
- A recuperação usa intervalos de 650 ms, 1,3 s e 2,6 s após exceções consecutivas. Uma leitura concluída reinicia a contagem. Uma falha persistente pode exigir a reabertura do painel. A simulação não cobre a queda do processo de renderização.
- [Instalador](https://github.com/hc6q/Search-Win/actions/runs/53169940762) validado no Windows com atualização da Alpha 52, reabertura, restauração da aba, reinstalação, arraste, cancelamento e preservação da sessão após desinstalação.
- [Hashes e pacotes](https://github.com/hc6q/Search-Win/actions/runs/53170256695) validados no GitHub e após download. Os dois ZIPs passaram no teste de integridade, incluindo a conferência dos quatro pesos originais da Inter. O código do atualizador encontrou a Alpha 53 no feed público e validou o SHA-256 do instalador.
- A [execução da tag publicada](https://github.com/hc6q/Search-Win/actions/runs/53170464460) passou.

### Validação adicional com Dark Reader

O [teste em perfil descartável](https://github.com/hc6q/Search-Win/actions/runs/53170538133) usou o pacote assinado do Dark Reader 4.9.138. A extensão gravou duas configurações de tema. O Search restaurou somente o brilho de 103 para 91 e preservou o contraste em 115. A leitura confirmou os valores em `chrome.storage.sync`. O teste não acessou uma conta nem verificou sincronização na nuvem, reinicialização ou a interface após a restauração.

A [primeira execução](https://github.com/hc6q/Search-Win/actions/runs/53170144373) falhou em um teste posterior de navegação porque a ajuda do Dark Reader ficou ativa. O teste agora restaura a aba original e fecha as abas criadas durante a instalação no perfil descartável. Essa mudança de teste é posterior à Alpha 53 e não altera o navegador distribuído.

## Alpha 52 · Ações e preferências de extensões

- Ao abrir uma extensão, o Search consulta o painel, título, contador e disponibilidade para a aba atual quando há uma única correspondência exata entre as páginas visíveis à extensão. Em caso de duplicidade ou falta de permissão, usa a ação geral. O uBlock Origin Lite mantém sua integração própria.
- Os ícones de extensões fixadas deixam de mostrar contadores, títulos e estados de outra aba ao trocar de página.
- Em **Extensions → escolha a extensão → Import preferences…**, você pode selecionar as cores de destaque e da barra de rolagem e a aparência dos controles do sistema nos grupos de tema compatíveis. Campos fora da seleção permanecem como estavam no destino.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Para atualizar, salve seu trabalho e abra **Settings → About → Check for updates**. As abas privadas serão fechadas.

### Evidências da Alpha 52

- [Testes do Windows em `34c100f`](https://github.com/hc6q/Search-Win/actions/runs/53163971750) passaram com 501 verificações. A extensão de teste definiu outro painel para a aba que recebeu o clique direito. O comando da barra de ferramentas abriu esse painel. Com outra aba de mesmo endereço na sessão, abriu o padrão. Também passaram o login simulado e a restauração nativa do uBlock Origin Lite.
- A identificação considera o endereço HTTP ou HTTPS completo, inclusive parâmetros e fragmento. O Search compara localmente as URLs já visíveis à extensão. Os indicadores são consultados ao abrir o painel e enquanto ele permanece aberto. A compatibilidade depende das APIs oferecidas pelo WebView2 e das permissões existentes. Identificar de forma independente duas abas idênticas segue pendente.
- [Instalador](https://github.com/hc6q/Search-Win/actions/runs/53163975808) validado na atualização da Alpha 51 com reabertura e restauração de aba. Também passaram reinstalação, arraste, cancelamento e preservação da sessão após desinstalação.
- [SHA-256 e integridade dos pacotes](https://github.com/hc6q/Search-Win/actions/runs/53164326013) conferidos no GitHub e após o download. O código do atualizador reconheceu a Alpha 52 no feed público e validou o arquivo do instalador. Os dois ZIPs contêm os quatro pesos originais da Inter.
- A [execução da tag publicada](https://github.com/hc6q/Search-Win/actions/runs/53164474047) passou. Depois da publicação, [o teste adicional em `578635a`](https://github.com/hc6q/Search-Win/actions/runs/53164537471) carregou duas páginas com a mesma URL em dois controles WebView2 do mesmo perfil. O Search recusou a associação ambígua. Quando o segundo controle navegou para outra página, recuperou o ID original. O commit acrescentou apenas o teste.

## Alpha 51 · Painéis de extensões

- Se o conteúdo chegar depois da abertura e ultrapassar a janela em mais de 16 px, o painel pode crescer uma vez por página. Arrastar a borda mantém o tamanho escolhido. Use **Reset panel size** no menu da extensão para voltar ao ajuste automático.
- Listas com rolagem própria continuam dentro do painel. Ao ajustar a janela, o Search considera a área útil do monitor e mantém as bordas visíveis mesmo em telas à esquerda da principal.
- O uBlock Origin Lite conserva o ajuste específico dele.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Para atualizar, salve seu trabalho e abra **Settings → About → Check for updates**. As abas privadas serão fechadas.

### Evidências e limites da Alpha 51

- [Windows e WebView2](https://github.com/hc6q/Search-Win/actions/runs/53156294418) passaram em `b9d21e6`. As 490 verificações incluem cálculos de posição em 100%, 125%, 150%, 175% e 200%, com coordenadas negativas e uma área útil reduzida. As escalas foram simuladas. Falta mover a janela entre monitores físicos.
- Uma lista de 500 itens rolou 800 px sem alterar a altura do painel. Em seguida, o conteúdo externo cresceu para 425 px e o painel se ajustou. O tamanho manual persistiu após a navegação e a reabertura. O backup nativo do uBlock Origin Lite foi restaurado.
- Após uma [falha de DNS no teste da tag anterior](https://github.com/hc6q/Search-Win/actions/runs/53137873007), o teste registra o domínio local antes de entregar a janela ao WebView2. O retorno direto e via `about:blank` passou com páginas locais. Não houve login com uma conta real.
- O [instalador](https://github.com/hc6q/Search-Win/actions/runs/53156318461) passou na atualização da Alpha 50, na reabertura com restauração de aba, na reinstalação, no arraste e no cancelamento. A sessão persistiu após a desinstalação. A [verificação do pacote](https://github.com/hc6q/Search-Win/actions/runs/53156643135) confere o SHA-256 do arquivo do Actions e dos arquivos anexados.
- O [teste da tag publicada](https://github.com/hc6q/Search-Win/actions/runs/53156780125) também passou. Os dois ZIPs baixados passaram no teste de integridade, com quatro pesos da Inter conferidos. O código do atualizador encontrou a versão no feed público e validou o instalador.

### Depois da Alpha 51 · branch windows

Em [c64ffe8](https://github.com/hc6q/Search-Win/commit/c64ffe8), a restauração seletiva reconhece `styleSystemControls`, `selectionColor` e `scrollbarColor` dentro de `theme` ou `Theme`. O primeiro aceita apenas booleanos. As duas cores aceitam `#RRGGBB`, `auto` ou uma string vazia. A seleção de campos preserva a cor da barra de rolagem e o CSS do destino quando esses campos ficam de fora. Os [testes no Windows](https://github.com/hc6q/Search-Win/actions/runs/53156451209) passaram com 494 verificações e uma extensão de teste. Ainda falta validar esses campos no Dark Reader real.

O [teste do menu de contexto](https://github.com/hc6q/Search-Win/actions/runs/53156881829) em `ac89461` confirmou que a extensão recebeu um ID de aba, que a URL coincidiu com a página clicada, que `chrome.tabs.get` encontrou a mesma página e que `chrome.action.getPopup` aceitou o ID e retornou o painel padrão. O registro contém apenas quatro booleanos. A extensão de teste tinha permissão para o endereço local. Isso ainda não demonstra que duas abas com o mesmo endereço e painéis diferentes possam ser distinguidas a partir da barra de ferramentas.

## Alpha 50 · Painéis dinâmicos e temas de extensões

- O Search lembra o tamanho do painel por perfil e extensão. Ao trocar de página, o painel se ajusta ao conteúdo até você redimensioná-lo manualmente. Para voltar ao ajuste automático, use **Reset panel size** no menu da extensão.
- Quando uma extensão compatível troca o painel global, o Search acompanha a mudança na janela aberta. Somente páginas do mesmo ID são aceitas.
- Se a extensão desativar a ação ou remover o painel, a janela fecha e o ícone fixado fica esmaecido. Clique novamente para consultar o estado atual. O botão direito continua permitindo abrir as opções e gerenciar a extensão.
- Em **Extensions → escolha a extensão → Import preferences…**, os grupos `theme` e `Theme` aceitam modo claro ou escuro, mecanismos de tema reconhecidos e quatro cores de esquema no formato `#RRGGBB`. A importação genérica não inclui CSS, listas de sites ou predefinições completas.

A consulta de mudanças permanece ativa apenas com o painel aberto. O suporte depende das APIs globais oferecidas pelo WebView2. Ações específicas por aba, extensões sem página de painel declarada e formatos proprietários continuam com limitações. O uBlock Origin Lite mantém sua integração específica.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve o trabalho antes de atualizar em **Settings → About → Check for updates**. As abas privadas serão fechadas.

### Verificações da Alpha 50

As 469 verificações locais incluem leitura de perfis antigos, persistência de tamanhos, isolamento de perfis e validação de modos, cores e mecanismos de tema. No Windows, a extensão de teste trocou o painel sem substituir a janela e passou pelos cenários de desativação, reativação, remoção do painel e recuperação. O texto pendente em Opções foi preservado. O teste também restaurou somente os campos de tema selecionados, preservando o CSS já presente no destino. A estrutura de tema foi simulada, sem validar o Dark Reader real.

[Integração com WebView2](https://github.com/hc6q/Search-Win/actions/runs/53137097734) · [Instalador e atualização da Alpha 49](https://github.com/hc6q/Search-Win/actions/runs/53137416644)

O instalador passou nos testes de arraste, cancelamento, reinstalação, atualização com restauração da aba e preservação da sessão após desinstalar. A [conferência dos pacotes](https://github.com/hc6q/Search-Win/actions/runs/53137743634) validou o SHA-256 do instalador e dos dois ZIPs. O atualizador reconheceu a Alpha 50 no feed público e conferiu o instalador baixado.

### Comparação dos painéis

O [Search original](https://github.com/hc6q/Search-Win/blob/main/Sources/Search/ExtensionPopup.swift) guarda o tamanho por extensão e usa 360 × 240 pontos na primeira abertura. O Windows agora inicia painéis comuns com as mesmas dimensões lógicas e mantém o tratamento específico do uBlock Origin Lite. O limite de 800 × 600 também coincide. O mínimo automático de 260 × 150 no Windows ainda difere. O teste no WebView2 simulou um redimensionamento para 384 × 278 e confirmou que a medida permaneceu após a navegação e a reabertura. Não houve comparação pixel a pixel em monitores físicos.

## Alpha 49 · Restauração da janela

- Ao sair da tela cheia, o Search recupera a posição e o tamanho da janela anterior. Se você começou com a janela maximizada, ela volta maximizada e mantém as dimensões anteriores para quando você clicar em Restaurar.
- Ao mudar de monitor ou escala, o Search calcula o tamanho pela escala do destino e ajusta a posição à área útil, considerando a barra de tarefas. Se a escala e a área útil permanecem iguais, o cálculo mantém as coordenadas originais. O Windows ainda pode limitar dimensões muito grandes.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Para atualizar, salve seu trabalho e abra **Settings → About → Check for updates**. As abas privadas serão fechadas.

### Verificações da Alpha 49

- As 462 verificações locais incluem 26 casos de geometria, com escalas entre 100% e 200%, origens negativas, barra de tarefas deslocada e redução da área útil.
- No Windows, o teste de integração substituiu o retângulo de restauração pelo tamanho da tela para reproduzir o efeito de trocar de monitor. A janela recuperou as dimensões testadas nos modos normal e maximizado. A página de Configurações voltou sem barras de rolagem indevidas. O executor tem um monitor. A mudança real entre duas telas com escalas diferentes continua pendente.
- No Chromium local, o teste de vídeo acionou o modo flutuante ao rolar e voltou à página sem pausar a reprodução com hls.js 1.5.18 e dash.js 4.7.4. Os vídeos eram sintéticos. Este resultado não cobre serviços comerciais, DRM nem todas as versões do WebView2.

[Integração no Windows](https://github.com/hc6q/Search-Win/actions/runs/53129955751) · [Pacotes e atualização da Alpha 48](https://github.com/hc6q/Search-Win/actions/runs/53130004779) · [Teste HLS e DASH](https://github.com/hc6q/Search-Win/blob/windows/Windows/tests/stream_pip.py)

### Investigação após a Alpha 49

No [teste isolado de ações de extensões](https://github.com/hc6q/Search-Win/actions/runs/53130451249), o WebView2 confirmou as mudanças globais de painel por `setPopup` e `getPopup`, além da desativação e reativação por `disable`, `enable` e `isEnabled`. O teste mediu as APIs do motor. A Alpha 49 consulta o endereço do painel na abertura e atualiza título e contador enquanto ele está aberto.

## Alpha 48 · Windows Hello e chaves de acesso

- Em **Settings → Passwords → Windows Hello and security keys…**, consulte se o Windows informa um autenticador integrado disponível. Continue para abrir as opções de entrada do Windows e configurar o Windows Hello ou uma chave de segurança.
- **Manage passkeys in Windows…** abre o gerenciador de chaves de acesso nas versões compatíveis do Windows 11. As chaves e a autenticação biométrica continuam sob controle do sistema.
- A exportação para PDF agora informa quando não consegue gravar o arquivo escolhido.
- Corrigido o vídeo que podia ficar flutuando ao rolar rapidamente de volta durante a abertura. O vídeo aberto manualmente continua flutuando.

Esta versão inclui as mudanças da Alpha 47 em preferências de extensões, atalhos por perfil e contadores. O suporte a chaves de acesso em cada site depende do WebView2 e da configuração do Windows. Os testes de cadastro e autenticação usaram dispositivos virtuais.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve o trabalho antes de atualizar. As abas privadas serão fechadas.

### Verificações da Alpha 48

O WebView2 concluiu o cadastro e a autenticação em uma origem HTTPS local com dois autenticadores virtuais CTAP2, um de plataforma e outro USB. O teste também confirmou foco em um campo dentro de um iframe de extensão, seleção automatizada de um arquivo de teste em formulário dinâmico, mudança da preferência de preenchimento e criação de PDF. A máquina de teste não tinha autenticador de plataforma disponível nem vozes instaladas. O teste de arquivo usa um documento sintético e não percorre o seletor nativo.

O teste local com Chromium reproduziu a abertura atrasada do vídeo flutuante com uma transmissão de teste gerada em canvas. O vídeo voltou à página ao rolar de volta e o modo manual permaneceu aberto.

[Integração com WebView2](https://github.com/hc6q/Search-Win/actions/runs/53123757516) · [Instalação e atualização](https://github.com/hc6q/Search-Win/actions/runs/53123810208)

## Alpha 47 · Preferências e ações de extensões

- Em **Extensions → escolha a extensão → Import preferences…**, abra um JSON simples ou com áreas `local` e `sync`. Confira a extensão e o perfil, marque os campos e clique em **Restore**. Se o arquivo não tiver ID, os campos começam desmarcados. Para vários backups com ID, use **Settings → Extensions → Restore extension preferences…**.
- O Search reconhece mais preferências de tema, leitura, tipografia e painel. Grupos que armazenam JSON em texto mantêm esse formato. O diálogo mostra quantos campos ou grupos foram ignorados. A configuração nativa do uBlock Origin Lite continua usando a restauração completa da própria extensão.
- Em **Keyboard shortcut** no menu da extensão, atribua **Ctrl+Shift+1** até **Ctrl+Shift+9** para abrir o painel, a lateral ou as opções. Os atalhos são por perfil, respeitam comandos existentes e ficam indisponíveis em abas privadas.
- Com o painel de uma extensão compatível aberto, o título e o contador dos ícones fixados acompanham mudanças, inclusive nas cores do texto e do fundo.

O suporte depende do WebView2 e do formato da extensão. O importador genérico aceita arquivos de até 4 MB e filtra preferências conhecidas. Não migra bancos inteiros, credenciais ou sessões. Para formatos próprios, use as opções da extensão.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve o trabalho antes de atualizar. As abas privadas serão fechadas.

### Verificações da Alpha 47

As 436 verificações locais incluem formatos de backup, identificação da extensão, campos incompatíveis e isolamento de perfis. No Windows, o teste com uma extensão local restaurou campos selecionados, preservou os demais, verificou storage.sync e testou o atalho e as cores do contador. O uBlock Origin Lite 2026.1228.1533 restaurou o backup nativo e reconheceu dois sites de teste. A compatibilidade permanece parcial para APIs exclusivas do Chrome e formatos de armazenamento próprios.

[Integração com WebView2](https://github.com/hc6q/Search-Win/actions/runs/53045560204) · [Instalação e atualização](https://github.com/hc6q/Search-Win/actions/runs/53122852669)

## Alpha 46 · Instalação e menus

![Progresso da instalação](docs/windows-alpha46/progress.png)

![Seleção em Settings](docs/windows-alpha46/menu-settings.png)

- Durante a instalação e a atualização, o Search mostra uma janela compacta com a etapa, a porcentagem e uma barra fina. A tela de arrastar continua sendo a confirmação.
- A seleção azul nos menus tem mais espaço nas bordas, cantos suavizados e atalhos com fundo mais discreto.
- O clique esquerdo fora do menu de contexto sobre a página fecha o menu. Também é possível continuar usando Esc ou escolher uma ação de extensão.

O instalador manual segue o tema dos aplicativos do Windows. A Alpha 45 ainda não envia a preferência do Search à etapa de progresso, então essa etapa usa o tema do Windows ao atualizar da 45 para a 46. Atualizações iniciadas na 46 já enviam essa preferência.

Prévia x64 sem assinatura digital. Requer WebView2 Evergreen. Salve o trabalho antes de atualizar pelo menu **Settings → About → Check for updates**. As abas privadas serão fechadas.

[Integração com WebView2](https://github.com/hc6q/Search-Win/actions/runs/53043703072) · [Instalação e atualização](https://github.com/hc6q/Search-Win/actions/runs/53043731537)

## Alpha 45 · Adaptações para Windows e temas da instalação

Referência do port nesta rodada — [72 commits do Search original](https://github.com/driceroland/Search/compare/92ae8df...d769fbd). A comparação inclui correções, testes e documentação. A tabela distingue as mudanças entregues das que continuam dependentes do motor ou do sistema operacional.

### Qual tema a janela usa?

| Como a janela foi aberta | Aparência |
| --- | --- |
| Executando Search-Setup-x64.exe diretamente | Tema dos aplicativos do Windows, mesmo se já houver uma instalação |
| Atualização pelo Search em Claro ou Escuro | Preferência do navegador, mesmo se o Windows estiver no tema oposto |
| Atualização pelo Search em Sistema | Tema dos aplicativos do Windows |

A janela acompanha mudanças do sistema enquanto aberta. A passagem da Alpha 44 para a 45 pelo atualizador ainda usa a janela da 44. O novo instalador manual já usa o tema do Windows. O progresso continua sendo exibido pelo Inno Setup.

![Instalação no tema claro](docs/windows-alpha45/panel-install-light.png)

![Instalação no tema escuro](docs/windows-alpha45/panel-install-dark.png)

![Atualização no tema escuro](docs/windows-alpha45/panel-update-dark-drag.png)

![Atualização no tema claro](docs/windows-alpha45/panel-update-light.png)

### Mudanças do original

| Área | Adaptação no Windows |
| --- | --- |
| Espaços e pins, #2946 | Em **Spaces & Pins**, ative **Space name above the tabs** e **Fold pins under the space’s name**. O nome alterna a exibição de favoritos e pins na lateral expandida. As abas comuns ficam disponíveis. O estado fica no perfil local, separado por espaço. |
| Arraste, #2911 | Solte um pin em lista no primeiro quarto do cabeçalho para inseri-lo antes da pasta. Soltar no centro continua colocando o pin dentro dela. |
| Espaços | Exclusão pelas configurações com confirmação e transferência das abas. Renomear o espaço conserva o estado das pastas. |
| Safe Links, #2931 | A regra do espaço considera o destino do Outlook ou Teams. O navegador abre o link protegido original. Destinos ambíguos não definem o espaço. |
| Vídeo, #2923 e #2889 | **Media** e informações do site permitem desativar Picture in Picture só na aba privada ou por site no perfil normal. **Browsing** oferece transição gradual nos controles de velocidade do Search e vídeo flutuante ao rolar. O WebView2 pode exigir interação recente. A transição de velocidade usa a API de mídia da página, sem acesso ao buffer privado do WebKit. |
| Conexão, #2945 | Até três tentativas após 1, 3 e 8 segundos para uma navegação GET iniciada pelo Search que falhou por DNS, desconexão ou conexão redefinida. A tentativa espera a aba estar visível. Formulários e redirecionamentos ficam de fora. |
| Substituições de texto | Em **Keyboard & Mouse → Text replacements…**, adicione uma palavra de até 40 caracteres e uma frase. Espaço ou Enter aplica a substituição em campos de texto compatíveis com corretor desativado. O navegador registra as regras em um contexto isolado, com limite de dois segundos de inatividade. A função ignora campos de senha, abas privadas e documentos incorporados. As frases ficam no arquivo local de sessão. Evite armazenar dados sensíveis. |
| Sessão | Rejeição de formato mais novo, recuperação de gravação pendente em caso de dados incompletos e preservação da cópia de recuperação durante gravação. |
| Tela cheia, #2899 | Recalcula o tamanho ao mudar de monitor ou de escala. Falta validar em monitores físicos diferentes. |
| Scripts | Evita registrar novamente as mesmas regras do Search no mesmo WebView. O ciclo dos scripts internos de cada extensão pertence ao WebView2. |

![Espaço expandido](docs/windows-alpha45/panel-space-open.png)

![Espaço recolhido](docs/windows-alpha45/panel-space-folded.png)

Algumas funções já estavam presentes no Windows. Entre elas estão a navegação de extensões pelo teclado, os comandos de grupo, o histórico de abas visitadas, os favoritos em modo compacto, as pastas horizontais, os comandos de feedback, as margens de PDF e a preservação de ícones de abas abertas.

O teste da página de opções de uma extensão local confirmou um contexto seguro com as APIs chrome.tts.speak e PublicKeyCredential disponíveis. Esse resultado não garante que uma chave física ou uma voz específica funcione. A validação do tema simula as preferências opostas do Windows e do navegador e captura as quatro janelas.

[Integração no Windows](https://github.com/hc6q/Search-Win/actions/runs/53041760376) · [Instalador e atualização da Alpha 44](https://github.com/hc6q/Search-Win/actions/runs/53041851469)

## Alpha 44 · Pastas e falhas de conexão

### Pastas de pins

Arraste o cabeçalho de uma pasta sobre outra pasta, um de seus pins ou um pin em lista. Ao mover para baixo, a pasta fica depois do destino. Ao mover para cima, fica antes. A ordem dos pins dentro dela permanece igual e a aba ativa continua selecionada. O gesto funciona na lateral expandida e na barra horizontal com **Show pin folders in the horizontal tab bar** habilitado.

O Search salva as pastas recolhidas na sessão local de cada janela. Pastas homônimas de outros perfis ou espaços continuam independentes. A gravação exclui pastas sem pins persistentes. No modo compacto os ícones continuam acessíveis.

![Movimento de uma pasta na lateral](docs/windows-alpha44/panel-folder-moving.png)

### Tela de conexão

O Search mostra uma tela nativa em vez da página padrão do WebView2 quando a conexão falha. A tela acompanha o tema, exibe o domínio e mantém o endereço na barra superior. **Tentar novamente** abre o endereço completo, incluindo o caminho e os parâmetros. O botão faz uma nova navegação e não reenvia dados de formulário. As proteções de certificado continuam ativas.

O teste no Windows usa uma porta local sem servidor, troca de aba e volta. Depois inicia o servidor na mesma porta, aciona o botão e verifica o pedido HTTP e o carregamento da página. O teste não acessa a rede particular do usuário.

![Falha de conexão no tema escuro](docs/windows-alpha44/panel-connection-dark.png)

![Falha de conexão no tema claro](docs/windows-alpha44/panel-connection-light.png)

[Integração no Windows](https://github.com/hc6q/Search-Win/actions/runs/53039266577) · [Instalador e atualização da Alpha 43](https://github.com/hc6q/Search-Win/actions/runs/53039314228)

## Alpha 43 · Instalador e atualização por arraste

Arraste o ícone do Search para a pasta Aplicativos. Soltar fora da pasta devolve o ícone ao início. Esc cancela o arraste e, fora dele, fecha a janela. Ctrl+Enter confirma. Na instalação manual, use a caixa de seleção ou a barra de espaço para escolher o atalho na área de trabalho.

A pasta representa a instalação por usuário em `%LOCALAPPDATA%\Programs\SearchWin`. O instalador mantém o Inno Setup para a cópia e o progresso. A janela de confirmação usa o ícone do Search e uma pasta desenhada para o port. O idioma acompanha o Windows em português ou inglês.

No navegador, a janela aparece ao revisar uma nova versão, antes de salvar a sessão e fechar. A verificação SHA-256, a proteção contra reinício durante downloads e a abertura automática continuam ativas. A atualização silenciosa após o gesto evita uma segunda confirmação. A Alpha 42 ainda usa a confirmação anterior para atualizar para a 43. A nova janela do atualizador vale para a próxima atualização feita a partir da 43.

![Instalador](docs/windows-alpha43/panel-install.png)

![Confirmação de atualização de uma cópia ZIP](docs/windows-alpha43/panel-update.png)

![Arraste em andamento](docs/windows-alpha43/panel-update-drag.png)

[Interface no Windows](https://github.com/hc6q/Search-Win/actions/runs/53006798190) · [Instalação e atualização da Alpha 42](https://github.com/hc6q/Search-Win/actions/runs/53006810449)

## Alpha 42 · Pastas de pins e arraste

Na lateral expandida, clique na pasta para alternar entre o cabeçalho e a lista completa. O botão direito permite renomear a pasta, desagrupar os pins ou escolher uma página. Desagrupar mantém as páginas fixadas. O modo compacto mostra os ícones individuais. Para usar as pastas na horizontal, marque **Show pin folders in the horizontal tab bar** nas configurações.

Arraste uma aba até o cabeçalho para fixá-la na pasta, inclusive quando estiver fechada. O navegador impede a fixação de abas privadas. Ao soltar, a posição e o tamanho da aba seguem uma mola amortecida durante 200 ms, com resposta de 0,30 s e amortecimento de 0,86. Reduzir animações elimina essa transição.

| Área | Entrega | Próximo passo |
| --- | --- | --- |
| Pastas e arraste | Cabeçalho, contador, menu, recuo, guia lateral e arraste de uma aba para a pasta | Mover a pasta inteira e memorizar o estado recolhido ao reiniciar |
| Preferências de extensões | Grupos com até quatro níveis, nomes em PascalCase e mais opções de editor, leitura, barra lateral e acessibilidade | Validar formatos específicos de outras extensões e informar campos incompatíveis |
| Fidelidade visual | Novos indicadores de pasta e movimento ao soltar a aba | Comparar lado a lado com o macOS em escalas de 125% e 150% e revisar a troca de monitor em tela cheia |

O backup usa uma lista de chaves conhecidas em storage.local e, quando disponível, storage.sync. O teste verifica a restauração de settings.appearance.UI.Editor.ShowMinimap, a exclusão de campos desconhecidos e a preservação dos valores locais fora da lista. A cobertura de extensões continua parcial. Permanecem pendentes os testes com GPU física, reprodução protegida e assinatura de distribuição.

[Integração no Windows](https://github.com/hc6q/Search-Win/actions/runs/53004264767) · [Instalador e atualização da Alpha 41](https://github.com/hc6q/Search-Win/actions/runs/53004324361)

![Pasta aberta na lateral](docs/windows-alpha42/panel-folders-sidebar.png)

![Pasta fechada após receber a aba](docs/windows-alpha42/panel-folders-closed.png)

![Pasta na barra horizontal](docs/windows-alpha42/panel-folders-horizontal.png)

## Alpha 41 · Atalho de extensões

O comportamento segue a [navegação por teclado do Search original](https://github.com/driceroland/Search/blob/6c3c82f/Sources/Search/Extensions.swift). No Windows o atalho padrão é Ctrl+Shift+E.

| Gesto | Resultado |
| --- | --- |
| Pressionar uma vez e soltar | A lista fica aberta. Um novo atalho fecha a lista. |
| Manter Ctrl e tocar em E novamente | A primeira extensão habilitada com painel, painel lateral ou opções é selecionada. |
| Continuar tocando em E | A seleção passa pelas extensões disponíveis e volta à primeira. |
| Manter E pressionado | O navegador ignora as repetições automáticas. |
| Soltar Shift, mantendo Ctrl | A seleção continua. |
| Soltar Ctrl após selecionar | Abre o painel escolhido, mesmo se a lista ainda estiver carregando. |
| Pressionar Esc, trocar de aba ou sair da janela durante a seleção | Cancela a escolha. |

O teste de integração usa três extensões locais num perfil temporário do WebView2. O teste simula os eventos no código do atalho, percorre o menu do Windows e verifica a identidade e o título do painel aberto. Não houve teste com teclado físico ou leitor de tela. Permanecem pendentes a navegação em listas que ultrapassam a altura da tela e a validação com extensões que usam APIs próprias do Chrome.

[Integração no Windows](https://github.com/hc6q/Search-Win/actions/runs/53002366442) · [Instalador e upgrade da Alpha 40](https://github.com/hc6q/Search-Win/actions/runs/53002764127)

![Seleção no menu de extensões durante o teste](docs/windows-alpha41/menu-extension-walk.png)

## Alpha 40 · Barra de endereço

O port adapta as correções de [rascunhos do original](https://github.com/driceroland/Search/compare/6c3c82f...98ddf035) aos dois campos do Windows.

| Ação | Resultado esperado |
| --- | --- |
| Trocar de aba ou de campo | O texto inacabado acompanha apenas a aba de origem. |
| Pressionar Esc em um site e voltar com Ctrl+L | A edição pode ser retomada. |
| Abrir o histórico por atalho | A nova aba que continha a pesquisa permanece disponível. |
| Digitar history e confirmar, ou usar Colar e abrir | O endereço ou comando já usado é descartado. |
| Selecionar um grupo ou outra aba nas sugestões | A aba de origem fica sem as palavras usadas para escolher o resultado. |
| Fechar, reabrir, copiar a aba ou reiniciar o Search | Não se restaura o texto não enviado. |

A restauração do texto não solicita sugestões remotas. Ao digitar em abas comuns, continuam valendo as preferências de sugestões do usuário. Os rascunhos não fazem parte do arquivo de sessão.

[Testes no Windows](https://github.com/hc6q/Search-Win/actions/runs/53001512217) · [Upgrade da Alpha 39](https://github.com/hc6q/Search-Win/actions/runs/53001574551)

## Mudanças do original incorporadas na Alpha 39

A referência desta rodada é [6c3c82f](https://github.com/driceroland/Search/commit/6c3c82f6819f5fc4fb3971fbd5d51e5bb8b2e1f0). A última versão publicada na comparação era 1.0.31. O port adapta mudanças ainda não lançadas da branch main. O diretório Swift do fork continua na base anterior.

| Área | Implementado no Windows | Limites |
| --- | --- | --- |
| Extensões | Ctrl+Shift+E abre a lista. Com Ctrl e Shift pressionados, novos toques em E percorrem as extensões com painel ou opções. Soltar abre a seleção. | A automação verifica abertura e encerramento da lista. Falta testar o gesto completo com muitas extensões. |
| Navegação | Ctrl+K mostra a trilha de visitas e preserva as posições ao selecionar uma aba da trilha. Ctrl+L oferece comandos com move ou group. | Selecione a sugestão antes de confirmar. Enter sem seleção continua pesquisando. Use View → Undo Group Move para desfazer o último movimento. |
| Espaços | Settings → Spaces & Pins → Spaces and profiles → Delete Space… pede confirmação e move abas e pins para o destino indicado. | Preserva o último espaço do perfil. O destino é o primeiro espaço restante. |
| Abas | Em Spaces & Pins, ative Show pin folders in the horizontal tab bar. Clique no pin ativo para recolher a pasta e arraste sobre um pin para entrar na pasta. Em Appearance, Bookmarks in the column of icons controla os favoritos na lateral compacta. | As pastas usam os rótulos das abas. A barra de favoritos do Windows continua acima da página. |
| Sessão | O Search lê novamente arquivos ocupados, tenta recuperar a gravação pendente quando possível, grava por último a janela ativa e mantém ícones de abas abertas. | A recuperação depende de uma cópia temporária íntegra. Não é um histórico de backups. |
| Feedback e PDF | Help → Send Feedback… ou give feedback prepara um rascunho local. Exportar PDF usa margem de 6,35 mm. | O fork está com Issues desativado. OK copia o rascunho. Impressoras físicas continuam sob controle do WebView2. |

### Acompanhamento

O ajuste Smoother speed changes do Mac usa uma preferência privada do WebKit sem equivalente público no WebView2. Permanecem pendentes testes de tela cheia em múltiplos monitores, navegação por gestos, ajustes de acessibilidade da lista de extensões e equivalência visual das pastas.

[Testes do aplicativo](https://github.com/hc6q/Search-Win/actions/runs/52998548212) · [Empacotamento e atualização](https://github.com/hc6q/Search-Win/actions/runs/52998705060)

## Atualizações automáticas

A Alpha 38 verifica novas versões e baixa o instalador em segundo plano. A instalação depende de confirmação. Em **Settings → About**, use **Automatic updates** para mudar essa preferência. O canal acompanha as prévias Alpha do Windows 0.1.0. A validação usa o SHA-256 informado pelo próprio GitHub. A assinatura digital permanece pendente.

O [teste de upgrade no Windows](https://github.com/hc6q/Search-Win/actions/runs/52995551694) instalou a Alpha 37 publicada, abriu uma aba, executou o instalador da Alpha 38 em modo de atualização e verificou a reabertura e a persistência do endereço. O teste inicia o instalador diretamente. O clique na notificação de uma versão futura ainda precisa de validação de ponta a ponta.

O [teste prolongado](https://github.com/hc6q/Search-Win/actions/runs/52910283272/job/163805823260) terminou em 120,4 minutos. Nas [24 medições](docs/windows-alpha38/session.csv), duas abas ficaram suspensas e o vídeo sintético na segunda janela continuou avançando. A soma dos conjuntos de trabalho passou de 183 MiB na primeira amostra para 138 MiB na última. Uma execução em máquina virtual não exclui vazamentos em outras condições.

## Etapas e evidências da Alpha 37

| Área | Verificação desta rodada | Ainda falta |
| --- | --- | --- |
| Sessões | Três ciclos de dez abas com os 30 rascunhos preservados. Suspensão da aba mais antiga e parada ao atingir a meta simulada. | Repetir em hardware físico. |
| Preferências de extensões | Exportação e restauração de campos de interface em dois níveis, preservando campos não selecionados. Armazenamento local e sync verificados. | Formatos próprios e dados fora da lista de preferências conhecidas. |
| Compatibilidade de extensões | Cor de contador RGBA, entrega de clique em menu nativo, painel por site e backup nativo do uBlock Origin Lite. | Mais extensões e APIs que o WebView2 ainda não expõe ao navegador. |
| Aparência | Reduce animations em Appearance, arraste imediato com essa opção e destaque de 140 ms seguindo Design.swift. | Comparação quadro a quadro com o macOS em diferentes escalas. |
| Privacidade | As assinaturas de fontes, Canvas e imagem WebGL deixaram de ser detectadas no BrowserLeaks com as três proteções. Desenho WebGL e captura de mídia continuaram funcionando nos testes. | O relatório WebGL continua detectável. As proteções não cobrem todos os contextos. |
| Gráficos e mídia | O novo teste em About verificou sete recursos no Windows. | GPU física e reprodução de conteúdo protegido com licença real. |
| Instalação | Instalação por usuário, reinstalação, abertura e desinstalação aprovadas. O hash da sessão foi preservado. | Assinatura de distribuição. |

## Resultados no Windows virtual

WebView2 158.0.4370.61, quatro processadores lógicos. As medições do laboratório usam perfil temporário. A suíte de duas horas iniciou na revisão 6602ed0, com a política de suspensão da Alpha 36. A distribuição da Alpha 37 foi compilada na revisão b26152d.

- A amostra WPT passou em 2.872 de 2.988 casos. As 116 falhas ocorreram em url-constructor. Acid3 marcou 96/100 e a variante do HTML5test marcou 574/588.
- O site válido BadSSL carregou. Certificados expirado, de outro domínio e de raiz não confiável retornaram erros de certificado. A conexão com o site de certificado autoassinado foi reiniciada, o que não permite atribuir o bloqueio ao Search.
- WebGL 2 via software, WebCodecs H.264, Media Source H.264 e API WebUSB estavam disponíveis. Não foi possível obter dispositivo WebGPU. Widevine aceitou o pedido de acesso, PlayReady não. O vídeo protegido do Bitmovin não avançou. A página de streams não apresentou os controles esperados para HLS e DASH.
- O teste da EFF retornou uma página de resultados sem classificação conclusiva no coletor. O BrowserLeaks exibiu o IP público e indicou “No Leak” no teste WebRTC. A página do Basemark redirecionou para GPUScore 4.
- Os resultados de Speedometer, JetStream e MotionMark estão no [relatório anterior](WEB-TESTS.md). Essa rodada não repetiu os três benchmarks.

[Laboratório](https://github.com/hc6q/Search-Win/actions/runs/52910283272) · [Extensões e diagnóstico](https://github.com/hc6q/Search-Win/actions/runs/52910732986) · [Instalador](https://github.com/hc6q/Search-Win/actions/runs/52910933072)

### Reprodução e diagnóstico

O [teste local de streaming](https://github.com/hc6q/Search-Win/actions/runs/52911153941) reproduziu até o fim um vídeo sintético silencioso de seis segundos. O Search registrou 72 quadros em DASH via dash.js e 72 em HLS via hls.js. O vídeo usou H.264 em segmentos MP4 de 160 × 90 pixels. Esse resultado não mede decodificação em alta resolução, DRM, adaptação de qualidade ou streaming comercial. Os reprodutores usados pelo teste não são distribuídos com o aplicativo.

![Diagnóstico de gráficos e mídia em máquina virtual Windows](docs/windows-alpha37/panel-hardware.png)
