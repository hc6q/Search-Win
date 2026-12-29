# Search-Win

A small, quiet web browser for Windows. An independent port of [Search](https://searchbrowser.app), originally built for the Mac by [Office Commun](https://officecommun.com).

![Search-Win, with its tabs down the left and a page taking the rest of the window](.github/sidebar-page.png)

**[Download for Windows →](https://github.com/hc6q/Search-Win/releases)** · Windows 10 or 11, x64 · free · experimental

Choose the ZIP with .NET included, or the smaller package if you already have the .NET 8 Desktop Runtime. Extract the whole folder and open `Search.exe`.

---

## What it is

Search-Win brings the idea behind Search to Windows: a browser with little between you and the page. Tabs down the left, or across the top if you prefer, and an address field for getting where you want to go. The sidebar can collapse to icons or disappear entirely.

It uses **Microsoft Edge WebView2**, with a Windows Forms interface written in C# on .NET 8. It relies on the shared WebView2 Evergreen runtime rather than bundling a separate copy of Chromium.

This is an experimental Windows port, not an official release from Office Commun. Some features of the original are still missing or behave differently.

## What it does

- **One field.** Type an address, a few words to search, or a browser command. Local suggestions are available, with optional online suggestions for supported search engines.
- **Tabs that stay out of the way.** Pin pages, group tabs, switch between spaces and profiles, and restore your session. Tabs can be created on demand and suspended when appropriate.
- **A sidebar that fits.** Resize it, move it to the right, switch to icons only, or hide it. Horizontal tabs and an optional toolbar are available too.
- **Up to four pages side by side.** Drag a tab onto a page or press `Ctrl+Alt+N` to split it. Drag the dividers to resize the panes.
- **Reading mode.** `Ctrl+Shift+R` reduces a supported page to its article.
- **Hide things you don't want to see.** `Ctrl+Shift+H` lets you choose an element to hide on a site.
- **Built-in blocking.** Basic domain and element rules block unwanted content, with per-site exceptions.
- **Video that follows you.** `Ctrl+Shift+P` opens picture-in-picture when supported by the page and engine.
- **Light, dark, or the system's own.** Choose an appearance, custom colors or an image, and optionally enable the Liquid Glass effect.
- **Bookmarks, history and downloads.** Searchable internal pages, available from the address field and keyboard.
- **Extensions.** Install unpacked extensions or packages from the Chrome Web Store. Compatibility depends on the APIs supported by WebView2.
- **Private tabs.** Each uses a separate InPrivate profile and is excluded from session restoration and application history.

<details>
<summary>More screenshots</summary>

**Vertical tabs**

![Search-Win with vertical tabs](.github/sidebar.png)

**Compact sidebar**

![Search-Win in icons-only mode](.github/sidebar-icons.png)

**Dark appearance**

![Search-Win in dark mode](.github/sidebar-dark.png)

**Horizontal tabs**

![Search-Win with horizontal tabs](.github/horizontal.png)

**Settings**

![Search-Win settings](.github/settings.png)

</details>

## What it doesn't do

The Windows version is still catching up with the original:

- No account, cloud sync, iCloud or Handoff integration.
- No application telemetry or automatic application updater.
- No dedicated password vault or equivalent integration with Apple's passkeys and verification codes.
- No guarantee of full Chrome extension compatibility or parity with the original content blocker.

See [WINDOWS.md](WINDOWS.md#cobertura-do-port) for the detailed feature comparison. Performance parity with the Mac version has not been established.

## Installing it

Windows 10 or 11 x64 and the [WebView2 Evergreen Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) are required. The light package also requires the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0).

Download a package from [Releases](https://github.com/hc6q/Search-Win/releases), extract it to a permanent folder and launch `Search.exe`. The executable is not yet distribution-signed.

To make it your default browser, choose **Settings → General → Make default**, then select it in Windows Settings.

To update, close the browser and extract the new version into another folder. Your profile remains in `%LOCALAPPDATA%\SearchWin`. If you move the executable, repeat the default-browser registration.

## Privacy, concretely

| What | Where it is |
| --- | --- |
| History, bookmarks, tabs and preferences | Local session data in `%LOCALAPPDATA%\SearchWin`. The session JSON is plain text. |
| Cookies and site data | WebView2's profile storage. |
| Passwords and form data | Managed by WebView2 when enabled. Saving and autofill start off. |
| Extensions | Extracted locally and managed by profile. Extensions may access pages within their permissions. |
| Search suggestions | Off by default. When enabled, partial queries may be sent to a supported search provider, except in private tabs. |

Private tabs use separate InPrivate profiles. Downloads and deliberately saved bookmarks can remain after closing them. Private browsing is not network anonymity or a guarantee of forensic deletion.

Search-Win has no telemetry of its own. Websites, extensions, search providers and the WebView2 runtime have their own network and privacy behavior.

## Keyboard

These are some of the defaults.

| | |
| --- | --- |
| `Ctrl+N` new window · `Ctrl+Shift+N` private tab | `Ctrl+L` address · `Ctrl+K` find tab |
| `Ctrl+T` new tab · `Ctrl+W` close · `Ctrl+Shift+T` reopen | `Ctrl+Tab` next tab · `Ctrl+1–9` jump |
| `Ctrl+S` hide sidebar · `Ctrl+Alt+S` icons only | `Ctrl+Shift+S` change tab orientation |
| `Ctrl+Alt+N` split or separate | `Ctrl+Alt+←/→` focus a split pane |
| `Ctrl+Shift+R` reading mode · `Ctrl+Shift+P` float video | `Ctrl+Shift+H` hide element · `Ctrl+Shift+U` restore |
| `Ctrl+F` find · `Ctrl+D` duplicate | `Ctrl+Shift+C` copy address · `Ctrl+Shift+V` paste and go |
| `Ctrl+B` bookmarks · `Ctrl+Y` history | `Ctrl+Shift+J` downloads · `Ctrl+,` settings |

See [WINDOWS.md](WINDOWS.md#uso) for the complete list and usage notes.

---

## For developers

### Building it

Windows 10 or 11 x64, the .NET 8 SDK and WebView2 Evergreen are required.

```powershell
git clone https://github.com/hc6q/Search-Win.git
cd Search-Win/Windows
dotnet run --project tests -c Release
dotnet publish Search.csproj -c Release -o dist
dotnet publish Search.csproj -c Release --no-self-contained -o dist-light
```

### How it's put together

- **C# and Windows Forms** for the desktop interface, **WebView2** for pages.
- The Windows implementation lives in [Windows/](Windows/). The original Swift implementation remains in [Sources/Search/](Sources/Search/) as a reference.
- Session restoration, profiles, tab management, browser panels, extension installation and appearance are implemented on the Windows side.
- The reader and basic filtering rules are derived from the original implementation.
- The optional Liquid Glass effect uses GDI+ and takes visual inspiration from [Lumen](https://github.com/SlayThat/Lumen_Browser).

### Testing it

Run the .NET tests with the command above. The [Windows workflow](.github/workflows/windows.yml) also builds a smoke-test variant, exercises WebView2 using a temporary profile and local test pages, and publishes Windows-UI screenshots as an artifact.

### Contributing

Windows-specific fixes, suggestions and pull requests are welcome. When reporting an [issue](https://github.com/hc6q/Search-Win/issues), include the port version, Windows version and steps to reproduce it.

### Credits and license

Search was originally created by [Office Commun](https://officecommun.com). The Windows port is maintained by [hc6q](https://github.com/hc6q). It is an independent project and is not affiliated with Office Commun.

MIT — see [LICENSE](LICENSE) and [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). The original Search name and app icon belong to Office Commun; the upstream project asks forks to use a different name before distribution.
