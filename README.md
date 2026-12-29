<div align="center">

# Search-Win

**Um navegador minimalista para Windows.**

Um port experimental do Search, com foco no conteúdo, em uma interface discreta e na organização de abas.

[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4?logo=windows)](WINDOWS.md)
[![.NET](https://img.shields.io/badge/.NET-8-512BD4?logo=dotnet)](https://dotnet.microsoft.com/download/dotnet/8.0)
[![License](https://img.shields.io/badge/License-MIT-green)](LICENSE)
[![Release](https://img.shields.io/github/v/release/hc6q/Search-Win?include_prereleases)](https://github.com/hc6q/Search-Win/releases)

**[Baixar para Windows](https://github.com/hc6q/Search-Win/releases)** · [Documentação](WINDOWS.md) · [Reportar problema](https://github.com/hc6q/Search-Win/issues)

</div>

## Sobre

Search-Win é uma adaptação independente do navegador [Search](https://searchbrowser.app), originalmente desenvolvido pela Office Commun para macOS.

O port preserva a proposta de uma navegação sem distrações, mas utiliza tecnologias próprias do Windows: **C#, Windows Forms, .NET 8 e Microsoft Edge WebView2**. Em vez de distribuir uma cópia própria do Chromium, utiliza o runtime WebView2 Evergreen.

> O projeto está em fase alpha. Alguns recursos do navegador original ainda não estão disponíveis ou funcionam de maneira diferente no Windows.

## Recursos

- **Interface minimalista:** abas verticais ou horizontais, barra lateral redimensionável, modo somente ícones e barra de ferramentas opcional.
- **Organização:** abas fixadas, grupos, espaços, perfis e restauração de sessão.
- **Split View:** até quatro páginas lado a lado, com divisores ajustáveis.
- **Pesquisa:** campo unificado para endereços, buscas e comandos.
- **Menos distrações:** bloqueio básico de anúncios e rastreadores, ocultação de elementos e modo de leitura.
- **Extensões:** instalação de extensões descompactadas ou da Chrome Web Store, sujeita à compatibilidade com WebView2.
- **Personalização:** temas claro, escuro e do sistema, imagens, cores e efeito Liquid Glass opcional.
- **Navegação privada:** perfis InPrivate separados por aba.
- **Ferramentas integradas:** favoritos, histórico, downloads, captura da área visível, impressão e DevTools.

## Instalação

### Requisitos

- Windows 10 ou 11 (x64).
- [Microsoft Edge WebView2 Evergreen Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).
- [.NET 8 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/8.0), apenas para o pacote leve.

### Download

1. Acesse a página de [Releases](https://github.com/hc6q/Search-Win/releases).
2. Baixe o pacote ZIP com .NET incluído ou a versão leve.
3. Extraia todos os arquivos para uma pasta permanente.
4. Execute `Search.exe`.

O executável ainda não possui assinatura de distribuição. O navegador pode ser definido como padrão em **Settings → General → Make default**.

Para atualizar, feche o navegador e extraia a nova versão em outra pasta. Os dados do perfil ficam separados em `%LOCALAPPDATA%\SearchWin`. Caso utilize o Search-Win como navegador padrão, refaça o registro após mudar o caminho do executável.

## Atalhos

| Atalho | Ação |
| --- | --- |
| Ctrl + L | Editar endereço ou pesquisar |
| Ctrl + K | Localizar aba |
| Ctrl + T | Nova aba |
| Ctrl + Shift + N | Nova aba privada |
| Ctrl + W | Fechar aba |
| Ctrl + Shift + T | Reabrir aba |
| Ctrl + S | Recolher ou expandir a barra lateral |
| Ctrl + Alt + S | Alternar modo somente ícones |
| Ctrl + Shift + S | Alternar posição das abas |
| Ctrl + Alt + N | Dividir ou separar páginas |
| Ctrl + Shift + R | Modo de leitura |
| Ctrl + Shift + H | Ocultar elemento |
| Ctrl + Y | Histórico |
| Ctrl + Shift + J | Downloads |
| Ctrl + , | Configurações |

A lista completa está na [documentação do Windows](WINDOWS.md).

## Privacidade

O Search-Win não possui telemetria própria, conta obrigatória ou serviço próprio de sincronização. Histórico, favoritos e preferências são armazenados localmente. Cookies e dados de sites são gerenciados pelo WebView2.

Sugestões online, salvamento de senhas e preenchimento automático começam desativados. O arquivo de sessão contém dados em texto simples e deve ser tratado como privado. Sites, extensões, mecanismos de pesquisa e o runtime possuem seus próprios comportamentos de rede e privacidade.

## Estado do port

O Search-Win ainda não oferece paridade completa com o original. Entre as limitações atuais estão:

- Ausência de sincronização iCloud, Handoff e atualizador próprio.
- Compatibilidade parcial com APIs de extensões e filtros avançados de bloqueio.
- Ausência de cofre próprio de senhas e de integração equivalente com passkeys.
- Diferenças visuais e funcionais em relação à versão macOS.

Consulte [WINDOWS.md](WINDOWS.md#cobertura-do-port) para a comparação detalhada. A equivalência de desempenho com o original ainda não foi demonstrada.

## Compilação

Com o SDK .NET 8 instalado, abra o PowerShell:

```powershell
git clone https://github.com/hc6q/Search-Win.git
cd Search-Win/Windows

# Executar testes
dotnet run --project tests -c Release

# Gerar pacote com runtime
dotnet publish Search.csproj -c Release -o dist

# Gerar pacote leve
dotnet publish Search.csproj -c Release --no-self-contained -o dist-light
```

A implementação Windows está em [Windows/](Windows/). O código Swift original permanece em [Sources/Search/](Sources/Search/) como referência.

## Contribuições

Sugestões, correções e melhorias específicas do Windows são bem-vindas. Ao relatar um problema nas [Issues](https://github.com/hc6q/Search-Win/issues), informe a versão do port, a versão do Windows e os passos para reproduzi-lo.

## Créditos e licença

- **Port para Windows:** [hc6q](https://github.com/hc6q).
- **Projeto original:** [Search — Office Commun](https://searchbrowser.app).
- **Motor web:** Microsoft Edge WebView2.
- **Referência visual do efeito Liquid Glass:** [Lumen](https://github.com/SlayThat/Lumen_Browser).

Este repositório é um port independente, não uma distribuição oficial da Office Commun. Os créditos e direitos sobre o nome e a identidade visual originais são preservados.

O código é disponibilizado sob a licença [MIT](LICENSE). Consulte também os [avisos de terceiros](THIRD_PARTY_NOTICES.md).
