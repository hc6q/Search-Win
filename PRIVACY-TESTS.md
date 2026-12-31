# Search para Windows · Alpha 35

## Como limitar a identificação por fontes

Em **Settings → Privacy**, ative **Limit font enumeration** e recarregue as páginas abertas. A opção vem desligada. Se um editor ou catálogo de fontes parar de funcionar, conceda uma exceção em **Site Information… → Allow font enumeration**. Você pode revogá-la em **Fingerprinting exceptions** sem mudar a permissão de leitura de pixels.

![Privacidade](docs/windows-alpha35/panel-privacy.png)

## O que mudou no BrowserLeaks

No Windows com WebView2 158.0.4370.61, o laboratório comparou a configuração padrão com as três proteções ligadas em conjunto. O teste procurou os resultados nas páginas do BrowserLeaks. Ele não mede a probabilidade de identificar uma pessoa.

| Resultado detectado | Padrão | Strict + Limit fingerprinting + Limit font enumeration |
| --- | --- | --- |
| Assinatura de fontes | Sim | Não |
| Assinatura Canvas | Sim | Não |
| Imagem WebGL com assinatura | Sim | Não |
| Relatório WebGL | Sim | Sim |
| Assinatura de glifos | Não | Não |

A comparação não isola o efeito de cada opção. A ausência da assinatura de glifos nas duas condições impede concluir se há proteção nesse caso.

## Cobertura e limites

O limite experimental de 24 combinações distintas por documento é compartilhado entre medições de elementos com fontes definidas diretamente no estilo, Canvas measureText e document.fonts.check. Depois do limite, novas combinações podem gerar NotAllowedError. As combinações já medidas, as famílias genéricas e as fontes web já carregadas continuam disponíveis. A página continua usando suas próprias fontes para desenhar o texto. A opção também bloqueia queryLocalFonts.

O teste local no Windows verificou o limite, a reutilização de fontes, o carregamento da Inter e a independência entre permissões de fontes e pixels. Os testes de retorno de login e do painel e backup do uBlock Origin Lite também passaram.

Ainda há caminhos fora da cobertura, como estilos herdados, workers, documentos novos e medições de poucas fontes. O bloqueio pode ser detectado. O próximo passo é validar editores e sites reais e medir o impacto em sessões prolongadas.

[Laboratório web](https://github.com/hc6q/Search-Win/actions/runs/52877889248) · [Testes de integração no Windows](https://github.com/hc6q/Search-Win/actions/runs/52877889211)

---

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
