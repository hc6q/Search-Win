# Search para Windows · testes da Alpha 33

Executamos o Search em máquinas virtuais Windows do GitHub Actions, com quatro processadores lógicos, tela de 1024 × 768 e perfil temporário por tarefa. O motor reportou WebView2 158.0.4370.61. A compilação Release com a opção LAB acrescenta um controlador de teste. A distribuição normal não executa esses testes. Os serviços externos receberam dados do ambiente de teste. Não medimos a instalação do usuário, uma GPU dedicada ou o macOS.

## Principais achados

- A mudança no bloqueador corrigiu a sobreposição no Acid3. A nota permaneceu em 96/100.
- As 116 falhas da amostra WPT se concentram no construtor de URLs.
- O teste WebRTC não apontou vazamento adicional, mas canvas, fontes e WebGL continuam permitindo identificação.
- É preciso testar reprodução real de HLS, DASH e DRM em uma máquina com GPU física.

## Desempenho

| Teste | Rodada 1 | Rodada 2 |
|---|---:|---:|
| Speedometer 3.1 | 22,5 | 20,1 |
| JetStream 2.2 | 233,168 | 238,687 |

Cada pontuação vem de uma execução do benchmark completo em tela cheia, em máquinas distintas. Maior é melhor dentro de cada teste. A primeira rodada usou o código 7c7d6d9, e a segunda, e40ff2b, com a mudança nas folhas de estilo do bloqueador. A variação entre máquinas e o número pequeno de repetições impedem atribuir ganho ou perda à atualização. Os retoques posteriores na interface e no backup não foram medidos nessas rodadas.

O **MotionMark 1.3.1 marcou 1.010,20 pontos** com alvo de 60 fps após a calibração de 300 quadros, na revisão 1b97094. O alvo não é uma média observada de quadros por segundo. A máquina do MotionMark tinha o mesmo tipo de ambiente virtual usado para os demais testes, mas o adaptador gráfico não foi identificado nesse processo.

O [endereço oficial do Basemark Web 3.0](https://web.basemark.com/) redirecionou para [GPUScore Web 4.0](https://web.gpuscore.com/), que se identifica como sucessor. Sem nota para a versão solicitada.

## Compatibilidade

- [HTML5test.co](https://html5test.co/) registrou **574/588** nas duas rodadas. A variante usa uma escala diferente da edição antiga de 555 pontos.
- [Acid3](http://acid3.acidtests.org/) registrou **96/100** nas duas rodadas. O texto sobreposto na primeira captura desapareceu após a mudança do bloqueador para folhas de estilo adotadas pelo documento. Restaram os casos 22, 23, 25 e 35, relacionados a nomes de elementos, namespaces, tipos de documento e `:first-child`. A indicação de 100/100 nas instruções do site é a meta. A leitura do elemento de pontuação foi 96.
- Nas páginas de [navegador](https://onlinehardwaretester.com/browser-tester/) e [GPU](https://onlinehardwaretester.com/gpu-tester/) do Online Hardware Tester, verificamos diretamente as APIs do motor. WebGL 2 criou contexto. WebAssembly, WebUSB e VideoDecoder estavam presentes. A API WebGPU existia, mas a solicitação de adaptador não retornou um dispositivo utilizável. O BrowserLeaks indicou renderização por software. A presença de WebUSB não confirma acesso a periféricos.

| Acid3 antes | Acid3 após a alteração |
|---|---|
| ![Sobreposição no título e ausência dos blocos](docs/windows-alpha33/acid-before.png) | ![Título e pontuação legíveis com os blocos de cor](docs/windows-alpha33/acid.png) |

### Amostra dos Web Platform Tests

Resultados da segunda rodada. A contagem usa somente as linhas de resultado de cada caso. As linhas internas de asserções da primeira coleta foram descartadas.

| Arquivo oficial | Passaram | Falharam | Total |
|---|---:|---:|---:|
| [Clonagem de nós](https://wpt.live/dom/nodes/Node-cloneNode.html) | 135 | 0 | 135 |
| [Relação entre nós](https://wpt.live/dom/nodes/Node-contains.html) | 1.482 | 0 | 1.482 |
| [Construtor de URLs](https://wpt.live/url/url-constructor.any.html) | 875 | 116 | 991 |
| [Base64](https://wpt.live/html/webappapis/atob/base64.any.html) | 380 | 0 | 380 |
| **Amostra** | **2.872** | **116** | **2.988** |

Os 96,1% se aplicam somente aos quatro arquivos. Para investigar as 116 falhas de URL, será preciso comparar os mesmos casos com uma instância do WebView2 sem as personalizações do Search.

## Privacidade e certificados

- [Cover Your Tracks](https://coveryourtracks.eff.org/) identificou uma impressão digital única na primeira máquina. Na segunda, o coletor não encontrou a mesma mensagem. Isso não demonstra anonimato. A classificação geral de bloqueio de rastreadores não pôde ser confirmada.
- [BrowserLeaks](https://browserleaks.com/) detectou o IPv4 público e os cabeçalhos HTTP. O teste WebRTC indicou “No Leak” e não mostrou IPv4 local. O site obteve impressões de canvas, métricas de fontes e WebGL e identificou o renderizador. O relatório registra apenas a presença desses sinais. Não copiamos IPs, hashes ou listas de fontes.
- [BadSSL](https://badssl.com/) abriu o controle com certificado válido. Na primeira rodada, o WebView2 rejeitou certificado expirado, nome de host divergente, certificado autoassinado e raiz não confiável. Na repetição, os três primeiros foram rejeitados novamente. A conexão com a raiz não confiável foi interrompida antes de confirmar o motivo.

## Vídeo e conteúdo protegido

No [demo DRM do Bitmovin](https://bitmovin.com/demos/drm), o motor expôs MSE e EME, reconheceu H.264 e sinalizou HLS em `canPlayType`. A consulta EME para CENC/H.264 aceitou Widevine e recusou PlayReady. Não houve avanço do vídeo protegido. Esses resultados não certificam Netflix ou outros serviços comerciais.

No [Bitmovin Stream Test](https://bitmovin.com/demos/stream-test/), as tentativas de DASH e HLS não mostraram avanço do vídeo. Na repetição pelo formulário não foram encontrados os controles de formato nem o vídeo do player. A reprodução dos dois formatos permanece inconclusiva. A indisponibilidade do player nessa execução não permite atribuir a falha aos decodificadores do navegador.

## Reprodução dos testes

- [Primeira rodada](https://github.com/hc6q/Search-Win/actions/runs/52873227642) e [segunda rodada](https://github.com/hc6q/Search-Win/actions/runs/52873912269) com resultados nos artefatos web e capturas Acid3. As tentativas iniciais de MotionMark foram descartadas porque a automação ainda não verificava se a calibração havia terminado.
- [MotionMark com calibração](https://github.com/hc6q/Search-Win/actions/runs/52874139240) e [repetição do Bitmovin](https://github.com/hc6q/Search-Win/actions/runs/52874719184).
- [Validação da distribuição](https://github.com/hc6q/Search-Win/actions/runs/52874340884) com 387 verificações, teste de interface no Windows, restauração de preferências, contador, uBlock Origin Lite e retorno de login em duas origens locais.

Em um Windows descartável, na raiz do projeto, compile com `dotnet publish Windows/Search.csproj -c Release -p:DefineConstants=LAB -o dist`. Execute `dist\\Search.exe` com um único argumento por vez, escolhido entre `speed`, `jet`, `motion`, `checks` e `media`. Feche antes outras instâncias do Search. Cada execução acessa serviços externos e acrescenta os resultados a `metrics.txt` na pasta de trabalho. Mantenha a janela em primeiro plano. Para avaliar uma GPU física ou DRM, repita no equipamento de destino.
