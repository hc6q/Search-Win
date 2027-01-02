# Search para Windows x64

Versão experimental do fork de hc6q. O projeto original, de Office Commun, permanece em `Sources/Search`. A implementação Windows usa C#, Windows Forms e o Microsoft Edge WebView2 Evergreen. Não há sincronização iCloud nem telemetria própria. A partir da Alpha 38, o atualizador consulta o GitHub Releases.

A [Alpha 1 publicada](https://github.com/hc6q/Search-Win/releases/tag/windows-v0.1.0-alpha.1) corresponde a `0e55bcb`. A Alpha 2 traz a interface atualizada, a instalação de extensões da Chrome Web Store e a restauração da rolagem e dos divisores. A Alpha 3 traz páginas internas, menus contextuais e a barra lateral redimensionável. A Alpha 5 adiciona o modo só com ícones e grava a sessão em segundo plano. [Downloads para Windows](https://github.com/hc6q/Search-Win/releases).

Em **Settings → Appearance → Window buttons on the right**, mova os botões de minimizar, maximizar e fechar para o canto superior direito. Desative a opção para voltar à posição original.

Dê dois cliques na área livre da barra superior para maximizar a janela ou voltar ao tamanho anterior. Para usar a tela inteira e ocultar as barras, pressione **F11**.

Se a abertura da aba for interrompida com E_ABORT, aguarde a tentativa automática. Caso a mensagem permaneça, selecione **Tentar novamente**, pressione **Ctrl+R** ou digite outro endereço. Não é necessário limpar os dados para tentar novamente.

Ao procurar uma aba aberta com domínio internacionalizado, confira o nome em Punycode na lista de sugestões.

Ao recarregar a resposta de um formulário, escolha **Cancel** para manter a página ou **Continue** para reenviar os dados. Um novo envio pode repetir uma compra ou outra ação no site.

Para escolher uma impressora pelo diálogo do Windows, abra uma página e use **File → Print via Windows…**. **Ctrl+P** abre a prévia do navegador. Para salvar o documento sem usar uma impressora, escolha **File → Export as PDF…**.

Com um vídeo em tela cheia, pressione **Esc** para voltar à página. Se você ativou **F11** antes de ampliar o vídeo, o navegador permanece em tela cheia até você pressionar **F11** novamente. Mudar de aba encerra a tela cheia do player.

## Recursos e limpeza na Alpha 29

Em **Settings → General → Resource controls**, ajuste os limites para todas as janelas. **Reset limits → Apply** desliga os controles.

- **RAM target** mostra a soma aproximada dos conjuntos de trabalho do Search e do WebView2, que pode contar memória compartilhada mais de uma vez. Acima da meta, o Search verifica as abas a cada 30 segundos. Começa pela mais antiga em segundo plano e mede novamente 250 ms depois de cada suspensão. Abas visíveis, fixadas, reproduzindo áudio, carregando, com downloads ativos ou marcadas para ficar acordadas são preservadas. O consumo pode ultrapassar a meta.
- **CPU cap** usa um Job Object do Windows para limitar de 10% a 90% a CPU do Search e dos processos que herdarem o limite. Se o WebView2 já iniciou, reinicie o Search ao ativar pela primeira vez. **Page CPU slowdown** aplica uma desaceleração adicional de 2× a 12× às páginas.
- **Bandwidth per tab** controla envio e recebimento por aba web, de 256 Kbps a 100 Mbps. A taxa total pode ser maior com várias abas. Requisições do aplicativo, extensões e downloads externos podem ficar fora desse controle.

Em **Settings → Privacy → Clear browsing data and cache**, confira o perfil. Apenas o cache de disco vem marcado. As opções adicionais incluem histórico, registros de downloads, cookies, armazenamento dos sites, preenchimento automático e senhas. A limpeza dos registros de downloads preserva os arquivos no disco.

## Personalizar espaços

Em **Settings → Spaces & Pins → Edit Space…** ou **Spaces & Profiles → Edit Space…**, personalize o espaço atual. Escolha um ícone, uma cor e a posição com **Move earlier** ou **Move later**. O atalho exibido na prévia acompanha a posição. **Reset style** volta ao estilo padrão, mantendo nome e posição. Confirme com **Save**. A alteração vale para as janelas do mesmo perfil. A moldura recebe um tom discreto da cor escolhida. O conteúdo da página mantém as próprias cores.

Use **Export Space…** para o espaço atual ou **File → Export Spaces…** para os espaços da janela. O JSON preserva ícones, cores, ordem e letras das abas fixadas entre instalações Windows. O HTML de **Export Space…** guarda apenas links e pastas. Na importação JSON, espaços de mesmo nome ganham sufixos como (2). Os espaços novos ficam após os existentes. O Mac usa outra paleta e outros símbolos, com correspondências aproximadas. O JSON preserva as cores, a direção e o grão do gradiente. A intensidade é específica do Windows.

Em **Settings → Spaces & Pins → Edit Space… → Gradient…**, escolha um dos seis modelos ou personalize duas ou três cores. Confirme com **Apply** e depois **Save**.

## Instalação

1. Use Windows 10 ou 11 x64 com [WebView2 Evergreen](https://developer.microsoft.com/microsoft-edge/webview2/). O Windows 11 normalmente já o inclui.
2. Para instalar, abra `Search-Setup-x64.exe`. Desde a Alpha 43, marque a opção de atalho se quiser e arraste o Search até **Aplicativos**. A pasta representa `%LOCALAPPDATA%\Programs\SearchWin`. Ctrl+Enter confirma pelo teclado. Esc cancela o gesto ou fecha a janela. O instalador ainda não tem assinatura digital.
3. Se preferir a versão portátil, escolha o ZIP com .NET incluído ou o pacote leve. O leve exige o [Desktop Runtime .NET 8 x64](https://dotnet.microsoft.com/download/dotnet/8.0).
   Extraia a pasta inteira para um local permanente. Abra `Search.exe`. O executável ainda não tem assinatura de distribuição.
4. Para associar links externos, abra **Settings → General → Make default** e escolha o aplicativo nas configurações do Windows. Essa ação opcional registra HTTP e HTTPS no usuário atual. Mover a pasta depois exige repetir o registro.

Para atualizar, abra **Settings → About → Check for updates**. Salve o trabalho antes de confirmar. A partir da Alpha 43, arraste o ícone até a pasta para autorizar o reinício. Abas privadas serão fechadas. A atualização pelo aplicativo instala a versão por usuário, inclusive quando iniciada pelo ZIP. Para manter o uso portátil, feche o aplicativo e extraia o novo ZIP em outra pasta.

Para remover a versão instalada, use **Aplicativos instalados** no Windows. Para o ZIP, remova a pasta extraída. O perfil fica separado em `%LOCALAPPDATA%\SearchWin`. Se o aplicativo for o navegador padrão, refaça o registro após trocar o caminho. Escolha outro navegador padrão antes de desinstalar. Os dados locais permanecem até serem apagados pelo usuário.

## Importação de outro navegador

Abra **Settings → General → Import from another browser** em uma aba normal. Escolha o perfil detectado, confira os totais, desmarque o que quiser manter fora do Search e clique em **Import**. O botão **Other files…** mantém os importadores de HTML e JSON. Se algum banco estiver ocupado, feche o navegador de origem e clique em **Rescan**. O Search não encerra programas, move arquivos ou grava no perfil de origem.

- **Favoritos e histórico.** O Search procura perfis nos diretórios padrão de Chrome, Edge, Brave, Vivaldi, Opera, Opera GX, Chromium, Arc, Yandex, Thorium, Firefox, Zen e LibreWolf. Instalações portáteis ou em diretórios personalizados podem ficar fora da lista. A importação preserva favoritos existentes e usa o caminho da pasta para distinguir links iguais. O histórico do Search comporta até 5.000 endereços por perfil, com prioridade para os que já estavam salvos.
- **Chrome, Edge, Brave e derivados.** Em **Tabs**, escolha uma sessão pela data ou use **Tabs file…** para selecionar um arquivo `Session_*`, `Last Session` ou `Current Session` de até 16 MB. O leitor aceita SNSS v1 e v3, recupera as abas web abertas, a ordem, as fixadas, a seleção e grupos nomeados compatíveis. Se o navegador estiver gravando, feche-o e use **Rescan**. Para formatos protegidos ou diferentes, use uma exportação compatível.
- **Firefox, Zen e LibreWolf.** Em **Tabs**, escolha uma sessão detectada pela data. O Search procura a sessão salva e as cópias de recuperação e anterior. A prévia mostra janelas, abas e fixadas. **Tabs file…** também aceita arquivos `.jsonlz4` e `.baklz4` de até 16 MB, com limite de 64 MB depois da descompressão em memória. Se o arquivo estiver sendo atualizado, use **Rescan** ou escolha outra cópia.
- **Sessões JSON.** Em **Tabs file…**, abra uma exportação JSON de até 16 MB e escolha a sessão na lista. O Search reconhece objetos com `windows` e `tabs`, janelas com listas de abas por ID e arquivos com várias sessões em `sessions` ou na raiz. Para abas com `entries`, usa a posição `index` do Firefox. Restaura URLs HTTP(S), títulos, fixadas, grupos nomeados compatíveis e a aba ativa. Abas e janelas marcadas como privadas ficam de fora. Cada janela nova carrega a aba selecionada. Janelas abertas com as mesmas URLs, ordem, grupos e fixações no mesmo perfil e espaço são ignoradas ao repetir. A escolha do arquivo desmarca as demais categorias.
- **Abas.** Salve as abas da janela antiga numa pasta com Ctrl+Shift+D. No Search, selecione a pasta em **Tabs**. Também é possível escolher páginas de inicialização compatíveis ou abrir uma lista de URLs HTTP(S), uma por linha, ou favoritos em HTML com **Tabs file…**. As abas ficam no espaço atual e carregam quando selecionadas. Não inclui automaticamente as janelas abertas, histórico de voltar e avançar, cookies, senhas ou sessões autenticadas.
- **Preferências.** Nos perfis Chromium, a barra de favoritos, a confirmação de downloads e o buscador reconhecido podem mudar as configurações globais do Search. No Firefox e derivados, a leitura cobre favoritos, histórico e sessões de abas.
- **Extensões.** Para itens compatíveis da Chrome Web Store, o Search baixa o pacote da loja, verifica a assinatura e pede revisão das permissões. Mantém extensões já instaladas. Tenta fixar as novas quando encontra o atalho de origem.

Em **Settings → Extensions → Restore extension preferences…** ou **Restore extension…** no importador, selecione um ou vários backups JSON de até 4 MB cada. O Search procura a extensão instalada e ativa e pede confirmação antes de aplicar cada arquivo. Para o uBlock Origin Lite, use o arquivo nativo `my-ubol-settings.json`. A restauração usa o módulo da própria extensão e depende da versão instalada.

Para outras extensões compatíveis, o submenu **Export preferences…** gera um arquivo vinculado ao ID. **Import preferences…** permite escolher campos compatíveis de `chrome.storage.local` e `chrome.storage.sync`. Também aceita JSON simples, áreas `local` e `sync` e grupos conhecidos que armazenam JSON como texto. Para um arquivo sem ID, escolha o destino no menu da extensão e marque os campos desejados. O diálogo informa quantos itens foram ignorados. Dentro de `theme` ou `Theme`, o Search reconhece modo 0 ou 1, mecanismos de tema compatíveis e cores de fundo e texto dos esquemas claro e escuro em `#RRGGBB`. CSS, listas de sites e predefinições personalizadas ficam de fora da importação genérica. O formato de cada extensão varia. Para configurações próprias, use **Open extension restore tools…**. Bancos privados de outros navegadores ficam na origem.

## Renderização na Alpha 12

As abas, os menus e os painéis internos usam Inter com suavização em tons de cinza, incluindo o peso Medium. Os ícones pequenos são desenhados em resolução quatro vezes maior e reduzidos para a escala do monitor. O cache guarda até 192 variações. Campos de edição, alto contraste e textos que precisam de outras fontes mantêm a renderização nativa. O WebView2 continua a renderizar os sites.

Os testes desenham amostras a 96, 120, 144 e 192 DPI em memória. A comparação com o Mac usa janelas de 1180 × 780 a 100% de escala. Símbolos, fontes, atalhos e controles do sistema ainda diferem.

## Aparência na Alpha 11

Em **Settings → Appearance**, escolha o tema claro, escuro ou do sistema. A Alpha 11 removeu o Liquid Glass e a amostragem contínua de páginas. Os perfis antigos recebem a interface opaca automaticamente. O papel de parede da nova aba continua disponível.

Arraste a aba pelo título ou ícone para ver a posição de encaixe na barra lateral, compacta ou horizontal. A interface inclui a Inter sob licença OFL na pasta Fonts. Os desenhos vetoriais da barra e dos ajustes seguem os símbolos indicados no código Swift. O pacote não distribui SF Symbols da Apple.

Em **Bookmarks**, use **New Folder…** para criar uma pasta local. Clique em uma pasta vazia para adicionar um favorito. Os favoritos aparecem com o nome da pasta e continuam pesquisáveis. Para exportar, use **File → Export Bookmarks…**. A exportação HTML inclui favoritos e seus grupos. Pastas vazias ficam no perfil local.

## Uso

Ao digitar a primeira letra de um domínio visitado pelo menos duas vezes, o Search completa o endereço e seleciona o restante. Pressione **Enter** para abrir a página inicial, **Backspace** para descartar a sugestão ou continue digitando. A frequência é calculada pelo histórico do perfil e usa a visita mais recente como desempate. Abas privadas ficam fora do recurso.

Digite um endereço, uma busca ou um comando como `favoritos`, `histórico`, `downloads` ou `configurações`. Use Ctrl+L para editar o endereço e Ctrl+, para abrir Settings. O ícone de ajustes no canto inferior esquerdo reúne os comandos. No modo horizontal ele fica à direita. Passe o cursor ao lado dos três círculos para ver os botões de navegação. Clique com o botão direito em uma aba para fixar, silenciar, agrupar ou mover. Arraste para reordenar ou solte sobre a página para dividir. Um clique com o botão do meio fecha a aba. A seta do mouse sobre uma aba também revela o botão de fechar.

| Atalho | Ação |
|---|---|
| Ctrl+L, Ctrl+K | Endereço, localizar aba |
| Ctrl+N, Ctrl+T, Ctrl+Shift+N | Janela, aba, aba privada |
| Ctrl+W, Ctrl+Shift+T, Ctrl+D | Fechar, reabrir, duplicar |
| Ctrl+Tab, Ctrl+Shift+Tab | Avançar ou voltar na lista de abas |
| Ctrl+1…9, Alt+1…9 | Escolher aba ou espaço |
| Ctrl+Alt+S | Alternar entre a coluna de ícones e a barra lateral com títulos |
| Ctrl+S, Ctrl+Shift+S | Recolher ou mudar a posição das abas |
| Ctrl+Alt+N, Ctrl+Alt+← ou → | Dividir ou separar, mudar o foco do painel |
| Ctrl+Shift+B, Ctrl+B, Ctrl+Y, Ctrl+Shift+J | Adicionar favorito, favoritos, histórico, downloads |
| Ctrl+F, F3, Shift+F3 | Buscar, próximo, anterior |
| Ctrl+Shift+R, Ctrl+Shift+P | Modo de leitura, vídeo flutuante quando permitido |
| Ctrl+Shift+H, Ctrl+Shift+U | Escolher elemento para ocultar, restaurar elemento |
| Ctrl+Shift+C, Ctrl+Shift+V | Copiar endereço, colar e abrir |
| Ctrl+O, Ctrl+P, F11, F12 | Arquivo local, imprimir, tela cheia, DevTools |
| Ctrl+Alt+Espaço | Abrir aba a partir de outro programa, se ativado |

Em campos de texto e editores, o Search deixa **Ctrl+B**, **Ctrl+Y** e **Ctrl+Shift+V** para o controle em foco. O editor determina se oferece negrito, refazer ou colagem sem formatação. Isso também se aplica quando o foco está em um quadro incorporado. Em componentes com Shadow DOM aberto, o Search acompanha o foco entre campos e botões internos. Em componentes fechados, pode não ser possível identificar o controle em foco. Para usar Favoritos, Histórico ou Colar e abrir com os atalhos padrão, primeiro tire o foco do campo ou do quadro. **Ctrl+L** continua abrindo a barra de endereço.

### Páginas do navegador e menus

Com o alto contraste do Windows ativo, as listas de Downloads, Histórico e Favoritos usam as cores do sistema para as linhas e o texto selecionado. Ao ligar ou desligar o alto contraste, a lista aberta atualiza as cores e mantém o item selecionado. A busca e a seleção de texto em Favoritos e Histórico também são preservadas.

Digite `search://settings/privacy`, `search://history`, `search://bookmarks` ou `search://downloads` no campo de endereço. Cada página reutiliza a aba correspondente no espaço e perfil atuais. A página é desenhada pelo aplicativo. Os endereços internos não são enviados para o mecanismo de pesquisa. Use Ctrl+W para fechar a aba.

Use o **botão de barra lateral com uma seta** na parte superior para alternar os títulos. Em barras estreitas ou sem cartões, o botão fica no centro do rodapé. Também há a opção **Icons Only** em **View** e **Settings → Tabs**. No modo compacto, a coluna tem 52 pontos e o botão de expandir fica abaixo dos controles circulares. O aplicativo lembra a largura anterior, o lado da barra e o modo escolhido por janela.

Passe o mouse sobre um ícone para ver o título e o domínio. Se o site não forneceu um ícone, o Search mostra uma inicial. Para fechar a aba ativa não fixada, mantenha o ponteiro sobre o ícone por meio segundo e clique no ×. O clique do meio e o Ctrl+W continuam disponíveis.

Arraste a divisória da coluna para ajustar sua largura de 120 a 440 pontos, conforme o espaço disponível. Clique duas vezes para voltar a 232. Para inverter o lado, use **View → Sidebar on the Right**. Depois de recolher a barra com Ctrl+S, encoste o ponteiro na borda da janela para mostrá-la sobre a página. Ctrl+S mantém a barra aberta. Na horizontal use a borda superior.

O botão direito na aba, na área vazia da barra ou no conteúdo da página abre comandos específicos. Os menus usam a navegação de teclado do Windows Forms e o aplicativo desenha as linhas, os destaques e os indicadores. Os comandos da página continuam sob controle do WebView2. Os diálogos de arquivos são os do Windows.

### Referência visual

As capturas do [aplicativo no Mac](https://github.com/hc6q/Search-Win/actions/runs/52395199308) orientaram o modo padrão em cartões. Para usar a aparência de `.github/screenshot.png`, desative **Show pages as cards** em **Settings → Appearance**. A janela segue as medidas de `Design.swift`, `Side.swift`, `Omnibox.swift` e `Settings.swift`. Em escala de 100%, a coluna tem 232 px, com linhas de 28 px e intervalos de 2 px. As abas fixadas ocupam quadrados de 34 px. A caixa de endereço mede até 560 × 50 px e a aba de ajustes tem coluna de 196 px. Os valores acompanham o DPI do monitor.

A interface usa fontes e símbolos do Windows. Tipografia, sombras, cantos, animações e menus de contexto podem diferir dos equivalentes da Apple. Os diálogos do sistema e as páginas usam os controles do Windows e do WebView2. O artefato Windows-UI da integração contínua registra a lateral, as abas horizontais, a aba vazia e os ajustes usando dados locais de teste.

### Menu de página e preferências na Alpha 30

Clique com o botão direito em uma página, imagem, link ou seleção. O Search mantém os comandos que o WebView2 fornece para esse contexto e encaminha o clique à extensão. Em páginas HTTP e HTTPS comuns, o menu também reúne as extensões ativas do perfil, com acesso aos painéis e opções declarados. Acima de cinco extensões, procure **Extensions**. Alguns comandos dependem de permissões, de um aplicativo externo ou de APIs indisponíveis no WebView2.

**Block element with uBlock Origin Lite…** permite selecionar um elemento e confirmar o filtro no domínio atual. O Search verifica a gravação na extensão antes de ocultar o elemento. Sem a extensão compatível, **Block element…** usa as regras do Search.

Em **Settings → Extensions**, o backup do Search inclui preferências simples reconhecidas na raiz e em `settings`, `preferences`, `options`, `appearance` e `ui`. Confira as chaves antes de confirmar. A restauração mescla as opções do mesmo ID e preserva os demais campos. Para dados fora dessa lista, use a exportação própria da extensão.

### Windows Hello e chaves de acesso

Em **Settings → Passwords**, use **Windows Hello and security keys…** para consultar a disponibilidade do autenticador integrado. O botão de continuar abre as opções de entrada do Windows. Para gerenciar chaves salvas em versões compatíveis do Windows 11, use **Manage passkeys in Windows…**. A consulta local não cria credenciais nem detecta chaves USB conectadas.

### Painéis de extensões

Em **Keyboard shortcut** no menu de cada extensão, escolha Ctrl+Shift+1 a Ctrl+Shift+9. Os números ocupados ficam indisponíveis. Escolha **None** para liberar o número. Desativar ou remover a extensão também libera o atalho. Os atalhos pertencem ao perfil e não se aplicam às abas privadas. Enquanto o painel estiver aberto, o Search consulta mudanças no título e no contador de ações compatíveis.

**Open side panel** abre o painel declarado em `side_panel.default_path` numa janela redimensionável ao lado direito. Se a extensão declara um popup e oferece `chrome.action.getPopup`, o Search verifica se o endereço global mudou ao abrir a janela e enquanto ela estiver aberta. A extensão só pode fornecer uma página do próprio ID. Se a ação global for desativada ou o painel for removido, a janela fecha e o ícone fixado fica esmaecido. Clique novamente para verificar a disponibilidade. O botão direito mantém o acesso às opções. A consulta termina ao fechar o painel.

O painel acompanha a aba que o abriu e fecha ao trocar de aba ou endereço. Abra **Options…** para editar preferências em uma janela independente. Reabrir as opções da mesma extensão nesse perfil e janela traz a edição atual para a frente. Links diretos do painel para a página de opções declarada também usam essa janela quando o WebView2 sinaliza uma ação do usuário.

Abra **Extensions…** no menu principal ou clique na peça de quebra-cabeça. Cada extensão instalada tem um submenu. **Open panel** abre o painel declarado no manifesto e **Options…** abre as preferências em uma janela redimensionável. **Pin to Toolbar** mostra a barra e fixa a extensão no perfil atual. O clique esquerdo abre o painel ou, se não houver painel, as opções. Com o botão direito você pode reordenar, desafixar, desativar ou remover. Se faltar espaço, use o menu Extensions.

**Disable in this profile** desativa a extensão no perfil inteiro. Para alterar apenas um site, use o painel da própria extensão quando ela oferecer esse recurso. O WebView2 pode não expor a aba ativa ou todas as APIs do Chrome. Um painel aberto não garante que o bloqueio por domínio seja compatível. Não há simulação de permissões do Chrome. Ações sem página declarada, popups específicos por ID de aba e extensões em abas privadas permanecem indisponíveis. Extensões de pasta instaladas antes desta versão podem precisar ser carregadas novamente. Não remova uma instalação sem salvar as preferências da extensão.

### uBlock Origin Lite

Ao abrir o painel oficial do uBlock Origin Lite em uma aba HTTP ou HTTPS, se o WebView2 não identificar o site, o Search informa à extensão apenas o nome do host da aba ativa do mesmo perfil. Selecione o nível de filtragem e recarregue a página após a confirmação. A extensão consulta e salva o nível no próprio perfil. Modos avançados dependem de permissões de acesso ao site. O recurso é específico do painel do uBlock Origin Lite da loja e pode mudar com atualizações da extensão. Não se aplica a abas privadas, páginas internas ou endereços IP.

### Extensões da loja

Na página de uma extensão da Chrome Web Store, clique em **Adicionar extensão ao Search** acima do site, mesmo se o botão da loja estiver desativado. Em português, **Usar no Chrome** também abre o instalador do Search. Use uma aba fora do modo privado.

Escolha **Menu → Extensions… → Install by link or ID…**. Cole o endereço HTTPS da página do item na loja ou o ID da extensão. Ao abrir a página da extensão, você também pode escolher **Menu → Instalar extensão desta página**. Confira o ID, o perfil, a versão e os acessos solicitados antes de confirmar.

O download é feito pelo serviço de atualização do Google somente após a solicitação. O Search verifica o pacote CRX3 e a identidade do editor, lê o manifesto e mantém a pasta extraída em `%LOCALAPPDATA%\SearchWin\Extensions`. Uma assinatura válida identifica a origem do pacote e não garante que a extensão seja confiável. O limite é 64 MiB para download e 256 MiB extraídos. A instalação depende da disponibilidade do pacote e do suporte do WebView2 às APIs usadas. As extensões da loja ainda não são atualizadas automaticamente.

### Dados e privacidade

- O arquivo `session.json` contém URLs, títulos, histórico, caminhos de downloads, favoritos, regras e preferências em texto simples. Trate o arquivo como privado. Cookies, dados de sites e preenchimento de formulários são geridos pelo WebView2 na pasta `Web`.
- Cada aba privada usa um perfil InPrivate próprio. Não é reaberta, não alimenta o histórico da aplicação e não envia sugestões online. Arquivos baixados e favoritos salvos deliberadamente permanecem. Não há garantia de anonimato na rede nem de eliminação forense dos dados.
- Sugestões online, salvamento de senhas e preenchimento automático começam desligados. As sugestões externas só estão disponíveis para Google, DuckDuckGo e Bing. Termos de pesquisa podem conter informações pessoais.
- Extensões descompactadas e scripts personalizados têm acesso às páginas. Use apenas código de confiança. Abra uma página normal para gerenciar as extensões do perfil.
- A transferência JSON aceita parte dos formatos `search-settings` e `search-spaces` v1. O exportador de espaços inclui os perfis da janela atual, grupos, páginas HTTP(S) e fixadas. Ignora abas privadas, rascunhos e arquivos locais. Um espaço com uma aba em branco também pode ser exportado. O importador simplifica os nomes dos perfis e mescla perfis de mesmo nome. Uma pasta hierárquica pode virar um grupo simples. Configurações transferidas incluem aparência, posição e visibilidade das abas, barra de favoritos, suspensão e bloqueio. Para outros navegadores use favoritos HTML.

## Cobertura do port

A referência foi a branch main do fork em `92ae8df`. O manifesto Swift declara apenas macOS 14. O diretório principal contém 327 arquivos Swift e 193.374 linhas nesse commit. O material sobre iPhone inclui participação no beta e serviços Apple. Não há um alvo iOS nesse checkout.

| Área do original | Implementação Windows e diferenças |
|---|---|
| Address, Engine, EngineSuggest, AddressCommands | Oito mecanismos, modelo HTTPS personalizado, sugestões locais e três provedores online, alguns comandos. Atalhos de pesquisa por site. Busca local por múltiplas palavras, com troca, omissão ou substituição de letras. Resultados exatos vêm primeiro. Switch to Tab reutiliza uma aba do espaço e perfil atuais. A busca privada exclui o histórico local. |
| Browser, TabBar, Pins, Spaces, Split, Profiles | Janelas, abas verticais e horizontais, fixação e retorno à origem, rótulos de grupo, espaços, perfis, regras de destino, até quatro colunas. Pastas RSS/Atom nos menus e grupos recolhíveis. Editor de nome, cor, ícone e ordem dos espaços. Falta a prévia sobreposta. |
| Sleep, Session, KeptScroll | Criação sob demanda e suspensão do WebView2. Preserva abas e proporções dos painéis normais. Restaura a rolagem vertical em páginas HTTP(S) quando a URL coincide e o site ainda está no topo. Páginas com carregamento tardio ou rolagem em contêineres internos podem divergir. Não restaura a pilha de navegação ou rascunhos. Não reproduz a política de pressão de memória do Mac. |
| Shield, Hidden, SiteStyles, UserScripts | Listas básicas de domínios e seletores extraídas do Swift, exceções, regras CSS e scripts por domínio. Faltam a linguagem avançada de filtros, assinaturas, tratamento específico de serviços de mídia e equivalência de bloqueio em frames. |
| Reader, Markdown, Translate | Extrator e estilo de leitura do Swift, Markdown local com HTML desativado para arquivos menores que 500.000 bytes e limite de tamanho do HTML. Faltam tradução local automática e variantes remotas de artigos. |
| History, Bookmarks, Downloads, Import | Pesquisa de histórico e favoritos, barra de favoritos, histórico até 5.000 endereços por perfil, downloads gerenciados pelo motor, transferência HTML e JSON parcial. Importação seletiva de perfis Chromium e Firefox em modo de leitura. |
| Passwords, Passkeys, MessageCodeTarget, Cards | Opções de senha e formulários do WebView2. Sem cofre próprio, migração de senhas, interface de passkeys equivalente, códigos do Mensagens ou cartões personalizados. |
| Extensions, Crx, ExtensionShims | Instalar pasta ou pacote CRX3 da loja com verificação da assinatura, ativar, desativar e remover por perfil. Painéis declarados, opções e ícones fixados por perfil. Faltam APIs suplementares do Search e equivalência de contexto com o Chrome. |
| Player, NativePiP, Screenshots, Inspector | Picture-in-picture do motor, captura da área visível ou de página inteira, impressão, PDF e DevTools do WebView2. Faltam controles avançados de mídia e pacotes especiais de inspeção. |
| Themes, HomeGrid, Shortcuts, HotKey | Aparência clara, escura e do sistema, cor e imagem próprias, atalhos editáveis e atalho global opcional. Grade Home de favoritos. Faltam galerias, murais e gestos equivalentes. |
| Windows, AppSites, Proxy, Scripting, Updater | Registro opcional de navegador e encaminhamento de links entre processos. Sem aplicativos independentes por site, controle de proxy por perfil, automação AppleScript/MCP equivalente, instalador assinado ou atualizador do Search. |
| AI, ICloudSync, Handoff | AI está desativada no original por `AI.shipped = false`. A versão Windows não integra o complemento, iCloud ou Handoff. |

## Compilação e testes

Na pasta Windows com SDK .NET 8, use os comandos abaixo.

```powershell
dotnet run --project tests -c Release
dotnet publish Search.csproj -c Release -o dist
dotnet publish Search.csproj -c Release --no-self-contained -o dist-light
```

O teste de interface em `.github/workflows/windows.yml` compila uma variante Debug com a constante SMOKE, usa um perfil temporário e arquivos locais e exige WebView2. O pacote de distribuição é Release. Para os testes JavaScript, execute `python tests/scripts.py` com Playwright e Chromium no PATH. Para regenerar o leitor e os filtros, use `python extract.py`. O ícone é compilado por `sh icon.sh` com Inkscape e ImageMagick a partir de `Icon/icon.swift`.

As medições da lista usam 1.000 abas vazias e uma página local. O teste de troca de abas carregadas alterna 40 vezes entre documentos locais e mede a seleção e a pintura da barra. A apresentação do conteúdo pelo compositor não entra no tempo. O teste de leitura JSON mede apenas o modelo em memória após a leitura do arquivo. Para uma comparação com o original ainda são necessários testes pareados de inicialização fria e quente, navegação nas mesmas páginas, memória com conteúdo real, reprodução de mídia, consumo em repouso e troca de abas carregadas. A equivalência de desempenho não foi demonstrada.

### Barra de ferramentas

O contorno das abas usa preenchimento com suavização e os cantos do conteúdo usam pequenas camadas transparentes com 64 amostras por pixel. No Windows 11 o compositor controla as curvas externas. No Windows 10 ou sem suporte a essas camadas, algumas bordas podem ficar quadradas.

**Menu → View → Show Toolbar** exibe a barra sobre a página, inclusive com as abas recolhidas. Clique no domínio para editar o endereço. Em janelas estreitas, use o menu para acessar os comandos que não couberem.

A opção **Pin Tab as Row** mantém o título visível na lateral expandida. No menu de uma aba fixada, use **Show Pin as Square**, **Change Letter…** ou **Move to Folder**. O comando **New Folder…** no espaço vazio da lateral fixa a página atual como primeira linha da pasta. O menu contextual da lateral lista as pastas e seus atalhos. A organização em vários níveis ainda não está disponível.


### Alpha 8

A lente da aba ativa refrata as cores da lateral. A seleção muda de forma durante o deslocamento e o reflexo acompanha o ponteiro. O Windows controla a disponibilidade das animações. A transição de largura reutiliza uma imagem temporária dos controles da lateral para que a página seja redimensionada uma vez.

| Onde | O que faz |
|---|---|
| Bookmarks → Add This Page to New Tabs | Mostra os favoritos da pasta Home abaixo da barra em abas novas comuns. Comece a digitar para escondê-los. |
| Bookmarks → New Live Folder… | Informe um feed RSS ou Atom HTTPS. O menu mostra até 12 posts por pasta no espaço atual. Sem cookies, limite de 2 MB, atualização manual, na abertura e a cada 30 minutos. Desative em Settings → Spaces & Pins para interromper atualizações automáticas. |
| View → Side Panel | Mantém uma aba de site ao lado de outras no mesmo espaço e perfil. Arraste o divisor para ajustar a largura. Os atalhos salvos ficam no perfil. Não inclui os painéis de extensões. |
| View → Tab Groups | Recolhe, expande, renomeia ou desfaz grupos. A lista de grupos recolhidos vale durante a sessão. |
| View → Darken This Site | Inverte cores por domínio e compensa a inversão em imagens e vídeos. Sites já escuros ou com fundos personalizados podem exigir que a opção fique desligada. |
| Settings → Browsing → Site search shortcuts | Cadastre uma palavra e uma URL HTTPS que contenha %s. Digite a palavra, um espaço e a busca no endereço. |
| File → Capture Full Page… | Salva PNG com até 16 mil pixels CSS por lado e 32 milhões de pixels CSS no total. Conteúdo carregado somente ao rolar pode ficar incompleto. |
| History → Archived Tabs… | Pesquisa abas arquivadas manualmente ou pela política opcional. São até 500 por perfil durante 30 dias. Limpar o histórico também limpa o arquivo. |
| Settings → Tabs → Close inactive restored tabs | Desligado por padrão. Somente abas HTTP(S) restauradas sem visualizador carregado são elegíveis. Exclui abas privadas, visíveis, fixadas, nomeadas, agrupadas, rascunhos e sites marcados para ficar ativos. |
| View → Show JavaScript Memory on Hover | Mede a memória JavaScript em uso, sem carregar abas suspensas. Não representa o processo inteiro. |
| View → Media | Reprodução, volume mudo, saltos e velocidade do primeiro áudio ou vídeo ativo da página principal. Conteúdo em frames de outros sites não é controlado. |

### Barra de endereços na Alpha 31

Com **Settings → Appearance → Show Toolbar** ativado, clique no endereço ou pressione **Ctrl+L** para editar a URL completa, pesquisar ou abrir sugestões. **Enter** confirma e **Esc** cancela. Uma nova aba mantém a busca central. Com a barra oculta, Ctrl+L abre o campo central. Com os controles da janela à direita e a barra visível, use o botão no canto superior esquerdo para alternar entre abas horizontais e laterais.

### Login com Google na Alpha 32

Se uma versão anterior ficou parada em `accounts.google.com/gsi/transform`, feche a aba cinza e inicie o login novamente pelo site. A aba auxiliar mantém o perfil da aba original e permite que o WebView2 entregue a resposta pelo canal aberto pelo site. Quando a página solicita o fechamento, o Search volta à aba original se a janela de login ainda estiver selecionada. As abas auxiliares de contas do Google ficam fora do histórico e da restauração de sessão do Search. O provedor ainda pode restringir o login em navegadores incorporados.

### Alpha 33 · Extensões e interface

**Settings → Extensions** aceita backups do Search que separam `chrome.storage.local` e `chrome.storage.sync`. O nome da segunda área vem da API da extensão. O Search não inicia sincronização com Google nem iCloud. Somente opções simples reconhecidas são exportadas, com a grafia original, inclusive `darkMode`, `dark_mode` e `dark-mode`. Se a leitura de sync falhar, o Search avisa antes de exportar só a parte local. A restauração valida ambas as áreas antes da gravação, confere o resultado e tenta reverter as alterações em caso de erro. Preserve um backup da extensão antes de sobrescrever preferências.

A partir da Alpha 54, se uma extensão continuar exibindo valores antigos após importar preferências, abra **Extensions → escolha a extensão → Restart extension…**. Salve as edições pendentes antes de confirmar. O Search fecha os painéis e opções dessa extensão em todas as janelas do perfil atual e a desativa e reativa sem remover sua instalação, fixação ou atalho. Se a reativação falhar, abra o mesmo menu e escolha **Enable in this profile**.

O Search lembra o tamanho do painel por perfil e extensão. Ao trocar de página, o painel se ajusta ao conteúdo até você redimensioná-lo manualmente. Para voltar ao ajuste automático, use **Reset panel size** no menu da extensão.

Na Alpha 52, ao abrir uma extensão, o Search procura uma única aba com o endereço completo entre as que a extensão já pode ver. Se a identificação for ambígua ou indisponível, usa a ação geral. O painel aberto acompanha mudanças de título, contador, disponibilidade e página. Ao mudar de aba ou endereço, o Search limpa os indicadores anteriores. A consulta para quando o painel fecha. O uBlock Origin Lite conserva sua integração específica. Links de opções declaradas em painéis laterais podem abrir uma janela de configuração separada.

A seleção das abas e os realces de configurações respeitam as opções de animação e alto contraste do Windows. As transições param quando terminam. Os testes web são executados somente na compilação de laboratório, separada da versão distribuída.

## Instalação e diagnóstico da Alpha 37

Baixe **Search-Setup-x64.exe** na página de releases para instalar no perfil do Windows. Feche o Search antes de atualizar. O pacote inclui o .NET e requer WebView2 Evergreen. O atalho do menu Iniciar é automático e o da área de trabalho é opcional. A desinstalação em **Aplicativos instalados** preserva a pasta de dados em `%LOCALAPPDATA%\SearchWin`. O programa fica em `%LOCALAPPDATA%\Programs\SearchWin`. A versão de testes ainda não tem assinatura de distribuição.

Em **Settings → Appearance → Reduce animations**, desative as transições de abas, menus e controles do Search. As preferências de acessibilidade do Windows continuam valendo.

Em **Settings → About → Graphics and media test**, verifique WebGL 2, WebGPU, WebCodecs, Media Source, WebUSB e o acesso aos módulos Widevine e PlayReady. Essa página local não testa licenças de plataformas de streaming.

A restauração de extensões aceita preferências de interface conhecidas em até dois níveis de grupos, como `settings.appearance.line_height`. Verifica os valores gravados e preserva outros campos. As extensões com formatos próprios podem exigir a ferramenta de backup do desenvolvedor.

## Alpha 38 · Atualizações automáticas

Instale esta versão manualmente uma vez. A Alpha 37 ainda não tem o atualizador. Feche o Search e execute **Search-Setup-x64.exe** com o mesmo usuário do Windows para reutilizar o perfil.

- Em **Settings → About**, o controle **Automatic updates** vem ligado. O Search consulta o GitHub 30 segundos depois de abrir e a cada seis horas. Inclui prévias públicas da série Windows 0.1.0 Alpha.
- O instalador é baixado em segundo plano. O Search verifica o tamanho e o SHA-256 publicado pelo GitHub e confere novamente antes da instalação. Isso não substitui uma assinatura digital.
- Clique na notificação ou use **Check for updates** em About ou no menu de ajuda. **Restart to update** salva a sessão, instala e reabre o Search. Finalize os downloads e salve formulários antes. As abas privadas são encerradas.
- Se você estiver usando o ZIP, ao confirmar uma atualização futura o instalador cria ou atualiza a instalação por usuário. A pasta extraída permanece intacta. Para continuar exclusivamente pelo ZIP, desative a opção e baixe novas versões manualmente.

O instalador e o ZIP completo incluem .NET. O ZIP light requer .NET Desktop Runtime 8 x64. Todas as versões precisam do WebView2 Evergreen. Prévia sem assinatura digital.
