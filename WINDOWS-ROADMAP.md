# Search para Windows · Alpha 38

[Baixar a versão](https://github.com/hc6q/Search-Win/releases/tag/windows-v0.1.0-alpha.38) · [Guia do Windows](WINDOWS.md) · [Medições de suspensão](SESSION-TESTS.md)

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
