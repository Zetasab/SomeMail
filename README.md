<p align="center">
  <img src="SomeMail/Assets/AppIcon.png" alt="SomeMail" width="112">
</p>

<h1 align="center">SomeMail</h1>

<p align="center">
  <b>All your mail. In one window.</b><br>
  <sub>Todo tu correo. En una sola ventana.</sub>
</p>

<p align="center">
  <a href="https://github.com/Zetasab/SomeMail/releases/latest"><img alt="Release" src="https://img.shields.io/github/v/release/Zetasab/SomeMail?style=flat-square&color=ff5a36"></a>
  <img alt="Windows 10 / 11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078d4?style=flat-square&logo=windows">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512bd4?style=flat-square">
  <img alt="No telemetry" src="https://img.shields.io/badge/telemetry-none-34d399?style=flat-square">
</p>

<p align="center">
  <a href="https://zetasab.github.io/SomeMail/">Website</a> ·
  <a href="https://github.com/Zetasab/SomeMail/releases/latest">Download</a> ·
  <a href="https://zetasab.github.io/SomeMail/changelog/">Changelog</a> ·
  <a href="#-english">English</a> ·
  <a href="#-español">Español</a>
</p>

---

## 🇬🇧 English

SomeMail is a free Windows app that brings your **Gmail** and **Outlook.com** accounts together in one window.
Each account is its own browser session running the official website you already know: SomeMail just puts them side by side,
tells you when new mail arrives and, if you want, helps you write with AI.

### ✨ Features

| | |
|---|---|
| 📬 **Many accounts, one window** | Gmail and Outlook.com, as many as you like, each with its own session. Switch with <kbd>Ctrl</kbd>+<kbd>1</kbd>…<kbd>9</kbd>. |
| 🔔 **New mail alerts** | Unread count per account, on the taskbar, in the title and in the tray. Mute any account. |
| 🌙 **Sleeping accounts** | Put accounts you don't use to sleep and free RAM. Wake them whenever you want. |
| 🖼️ **An icon for each account** | Pick any image; Gmail or Outlook stays as a small badge. |
| 🧭 **Sidebar or tabs** | Accounts on the left or on top, like a browser, with a compact icons-only mode. |
| 🎨 **Your look** | Light, dark or system mode, several color themes, English and Spanish interface. |
| ⚙️ **Fits your Windows** | Starts with Windows, lives in the tray, <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>M</kbd> to show or hide, remembers the window size and shows up in Windows search. |
| 🔄 **Update alerts** | Lets you know when there's a new version. It never downloads or installs anything by itself. |

### 🤖 Optional AI

A panel to the right of your mail, with its own conversation for each account. **AI drafts, you decide what gets sent**: it never sends anything by itself.

- ✍️ **New email with AI**: tell it what you want to say and to whom.
- ↩️ **Reply with AI**: jot down the idea and it drafts the reply.
- ❓ **Explain email**: a chat about the open email. In Gmail it reads the whole thread.
- 🎭 **Tone profiles** (Professional, Friendly or your own) and **signatures** in one click.
- 🔑 **Your provider, your key**: Claude (API or your claude.ai account), ChatGPT, Gemini, Grok or Groq.

### 🔒 Privacy

- No servers of its own, no accounts, no OAuth, no telemetry, no ads.
- Everything is stored on your PC, in `%LOCALAPPDATA%\MiCorreo`. API keys are encrypted with Windows (DPAPI).
- SomeMail doesn't send your emails anywhere on its own. Only when you use an AI feature, the text you write and the email in question are sent to the provider you chose, which processes it under its own privacy policy. If you don't set up any AI, nothing leaves your computer.

More in the [privacy policy](https://zetasab.github.io/SomeMail/privacy/).

### ⬇️ Download

Grab `SomeMail-vX.zip` from the [latest release](https://github.com/Zetasab/SomeMail/releases/latest). Inside you'll find two options; pick one:

| File | What it is |
|---|---|
| `SomeMail.exe` | **Portable exe, recommended.** Unzip it and open it, nothing to install. The first time, Windows may show SmartScreen: *More info* › *Run anyway*. |
| `SomeMail_x.y.z.w_x64.msix` | **Unsigned** installer package. You must sign it with your own certificate first; the steps are in the `readme`. |

Both include everything they need (no .NET install required).

**Requirements:** Windows 10 1809 or later, or Windows 11, 64-bit, with the Microsoft Edge WebView2 Runtime (included in Windows 11; if it's missing, the app tells you).

### 🛠️ Build from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/Zetasab/SomeMail.git
cd SomeMail
dotnet run --project SomeMail
```

<details>
<summary>Portable exe and MSIX package</summary>

Single-file portable exe:

```powershell
dotnet publish SomeMail\SomeMail.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

MSIX package (requires the Windows SDK; `-NoSign` leaves it unsigned):

```powershell
powershell -ExecutionPolicy Bypass -File SomeMail\packaging\Build-Msix.ps1 -NoSign
```
</details>

**Repository layout:** `SomeMail/` is the app (C#, WPF and WebView2) with its packaging scripts in `packaging/`; `docs/` is the [website](https://zetasab.github.io/SomeMail/) (GitHub Pages).

### 💬 Feedback and support

Found a bug or have an idea? Use **Settings › About › Report a problem / Suggest an improvement** in the app, or open an [issue](https://github.com/Zetasab/SomeMail/issues).
If SomeMail saves you time, you can [buy me a coffee ☕](https://buymeacoffee.com/cesassabf).

---

## 🇪🇸 Español

SomeMail es una app gratuita para Windows que junta tus cuentas de **Gmail** y **Outlook.com** en una sola ventana.
Cada cuenta es una sesión de navegador independiente con la web oficial de siempre: SomeMail solo las pone juntas,
te avisa cuando llega correo nuevo y, si quieres, te ayuda a escribir con IA.

### ✨ Funciones

| | |
|---|---|
| 📬 **Varias cuentas, una ventana** | Gmail y Outlook.com, tantas como quieras, cada una con su sesión. Cambia con <kbd>Ctrl</kbd>+<kbd>1</kbd>…<kbd>9</kbd>. |
| 🔔 **Avisos de correo nuevo** | Contador de no leídos por cuenta, en la barra de tareas, en el título y en la bandeja. Silencia la que quieras. |
| 🌙 **Cuentas en reposo** | Duerme las cuentas que no usas para liberar RAM y despiértalas cuando quieras. |
| 🖼️ **Un icono para cada cuenta** | Elige cualquier imagen; Gmail u Outlook se queda en un pequeño distintivo. |
| 🧭 **Barra lateral o pestañas** | Las cuentas a la izquierda o arriba, como en un navegador, con modo compacto de solo iconos. |
| 🎨 **A tu gusto** | Modo claro, oscuro o el del sistema, varios temas de color e interfaz en español e inglés. |
| ⚙️ **Encaja en tu Windows** | Se inicia con Windows, vive en la bandeja, <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>M</kbd> la muestra u oculta, recuerda el tamaño de la ventana y sale en el buscador de Windows. |
| 🔄 **Aviso de actualizaciones** | Te avisa cuando hay una versión nueva. Nunca descarga ni instala nada por su cuenta. |

### 🤖 IA opcional

Un panel a la derecha del correo, con su propia conversación para cada cuenta. **La IA redacta, tú decides qué se envía**: nunca envía nada sola.

- ✍️ **Nuevo correo con IA**: dile qué quieres contar y a quién.
- ↩️ **Contestar con IA**: escribe la idea y prepara la respuesta.
- ❓ **Explicar correo**: un chat sobre el correo abierto. En Gmail lee el hilo entero.
- 🎭 **Perfiles de tono** (Profesional, Amigable o los tuyos) y **firmas** con un clic.
- 🔑 **Tu proveedor, tu clave**: Claude (API o tu cuenta de claude.ai), ChatGPT, Gemini, Grok o Groq.

### 🔒 Privacidad

- Sin servidores propios, sin cuentas, sin OAuth, sin telemetría y sin anuncios.
- Todo se guarda en tu PC, en `%LOCALAPPDATA%\MiCorreo`. Las claves de API se cifran con Windows (DPAPI).
- SomeMail no envía tus correos a ningún sitio por su cuenta. Solo cuando usas una función de IA (redactar, contestar o explicar un correo), el texto que escribes y el correo en cuestión se mandan al proveedor que hayas elegido (Claude, ChatGPT, Gemini, Grok o Groq), que lo recibe y lo procesa según su propia política de privacidad. Tus claves de API se guardan cifradas en tu PC. Si no configuras ninguna IA, no sale nada.

Más en la [política de privacidad](https://zetasab.github.io/SomeMail/privacy/).

### ⬇️ Descarga

Descarga `SomeMail-vX.zip` de la [última versión](https://github.com/Zetasab/SomeMail/releases/latest). Dentro hay dos opciones; elige una:

| Archivo | Qué es |
|---|---|
| `SomeMail.exe` | **Exe portable, recomendado.** Descomprímelo y ábrelo, sin instalar nada. La primera vez Windows puede mostrar SmartScreen: *Más información* › *Ejecutar de todas formas*. |
| `SomeMail_x.y.z.w_x64.msix` | Paquete de instalación **sin firmar**. Antes tienes que firmarlo con tu propio certificado; los pasos están en el `readme`. |

Las dos llevan todo lo necesario (no hace falta instalar .NET).

**Requisitos:** Windows 10 1809 o posterior, o Windows 11, de 64 bits, con Microsoft Edge WebView2 Runtime (ya viene con Windows 11; si falta, la app avisa).

### 🛠️ Compilar desde el código

Necesitas el [SDK de .NET 10](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/Zetasab/SomeMail.git
cd SomeMail
dotnet run --project SomeMail
```

<details>
<summary>Exe portable y paquete MSIX</summary>

Exe portable en un solo archivo:

```powershell
dotnet publish SomeMail\SomeMail.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

Paquete MSIX (necesita el Windows SDK; con `-NoSign` lo deja sin firmar):

```powershell
powershell -ExecutionPolicy Bypass -File SomeMail\packaging\Build-Msix.ps1 -NoSign
```
</details>

**Estructura del repositorio:** `SomeMail/` es la app (C#, WPF y WebView2), con los scripts de empaquetado en `packaging/`; `docs/` es la [web](https://zetasab.github.io/SomeMail/) (GitHub Pages).

### 💬 Sugerencias y apoyo

¿Has encontrado un fallo o tienes una idea? Usa **Configuración › Acerca de › Reportar un problema / Sugerir una mejora** en la app, o abre una [incidencia](https://github.com/Zetasab/SomeMail/issues).
Si SomeMail te ahorra tiempo, puedes [invitarme a un café ☕](https://buymeacoffee.com/cesassabf).

---

<p align="center">
  <sub>SomeMail is not affiliated with Google or Microsoft. Gmail and Outlook are trademarks of their respective owners.<br>
  <a href="https://zetasab.github.io/SomeMail/privacy/">Privacy</a> · <a href="https://zetasab.github.io/SomeMail/cookies/">Cookies</a> · <a href="https://zetasab.github.io/SomeMail/legal/">Legal</a></sub>
</p>
