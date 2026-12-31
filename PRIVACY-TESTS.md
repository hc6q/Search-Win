# Search para Windows · Alpha 34

## Como usar as opções de privacidade

Em **Settings → Privacy**, escolha as opções de acordo com os sites que você usa. As duas são independentes e vêm desligadas. Recarregue as páginas já abertas depois de alterar os controles.

| Opção | Efeito | Possível impacto |
|---|---|---|
| Strict tracking prevention | Muda o nível de prevenção do WebView2 de Balanced para Strict nos perfis do Search. | Alguns recursos de terceiros, logins e vídeos incorporados podem parar de funcionar. |
| Limit fingerprinting | Restringe a leitura de pixels de Canvas 2D, OffscreenCanvas e WebGL no documento e em quadros acessíveis. Também limita o acesso ao identificador do renderizador via WEBGL_debug_renderer_info. | Pode impedir a exportação de imagens, leitura de cores e alguns efeitos gráficos. |

Se um editor precisar ler os pixels, abra **Site Information… → Allow Canvas and WebGL readback** na aba do editor. A exceção vale para o host da página principal e seus quadros. Outros subdomínios precisam de permissão própria. O nível Strict continua independente. Para revogar, desmarque a opção no site ou selecione o host em **Settings → Privacy → Fingerprinting exceptions** no perfil normal e recarregue a página. Em abas privadas, a exceção fica na memória da aba.

![Opções de privacidade no Search](docs/windows-alpha34/panel-privacy.png)

## O que medimos

Usamos um perfil de teste temporário no Windows com WebView2. A mesma tarefa abriu as páginas de [Canvas](https://browserleaks.com/canvas), [WebGL](https://browserleaks.com/webgl) e [fontes](https://browserleaks.com/fonts) do BrowserLeaks, primeiro com as duas opções desligadas e depois com ambas ligadas. O coletor registra apenas se encontrou uma assinatura, sem armazenar seu valor.

### Resultado no WebView2 158.0.4370.61

| Sinal ou função | Ambas desligadas | Ambas ligadas |
|---|---|---|
| Assinatura de imagem Canvas | Detectada | Ausente na coleta |
| Assinatura de imagem WebGL | Detectada | Ausente na coleta |
| Extensão de depuração do renderizador | Disponível | Bloqueada |
| Assinatura do relatório geral WebGL | Detectada | Detectada |
| Assinatura das métricas de fontes | Detectada | Detectada |
| Prevenção de rastreamento | Balanced | Strict |
| Vídeo sintético | Avançou | Avançou |

No teste de página local, a proteção impediu exportação de Canvas, leitura de pixels 2D, exportação em quadro vazio de mesma origem e leitura WebGL. Conceder a exceção liberou as quatro operações. Revogá-la reativou os bloqueios. Desligar a proteção restaurou a leitura. O retorno do login funcionou nos dois fluxos testados com a proteção ativa.

A primeira versão ainda permitia a exportação em um quadro vazio. A correção estendeu a restrição a quadros acessíveis à página e foi validada de novo no BrowserLeaks. Não houve coleta de IPs nem dos valores das assinaturas no relatório.

O teste de vídeo usa um fluxo sintético de Canvas para um elemento de vídeo sem áudio. O teste de login simula a troca de mensagens entre duas origens locais e a volta para a aba inicial. Esses testes não certificam serviços de streaming, conteúdo protegido por DRM ou login com uma conta real.

## Limitações

Esta proteção atua sobre APIs específicas nos documentos. Não cobre todos os contextos de execução, como workers, nem impede identificação por endereço IP, características de tela, métricas de fontes ou outras combinações de sinais. A restrição das próprias APIs também pode ser detectada. A ausência de uma assinatura no relatório indica apenas que o coletor não encontrou esse campo preenchido durante a medição.

[Teste local da interface, exceções e login](https://github.com/hc6q/Search-Win/actions/runs/52876271880) · [Comparação no BrowserLeaks](https://github.com/hc6q/Search-Win/actions/runs/52876271893) · [Teste inicial antes do ajuste em quadros](https://github.com/hc6q/Search-Win/actions/runs/52875896818)
