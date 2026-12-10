# Changelog

[English](#english) · [Español](#español)

## English

### [1.1.0.0] - 2026-12-10

#### Added
- AI panel to the right of your mail, with its own conversation for each account. Open it from the button strip and widen it by dragging its edge.
- New email with AI: tell it what you want to say and to whom, and you get a subject and body. Ask for changes and insert it into the email.
- Reply with AI: with an email open, jot down the idea and AI drafts the reply; inserting it opens the website's own "Reply".
- Explain email: a chat about the open email. In Gmail it reads the whole thread, including collapsed messages.
- Tone profiles (Professional, Friendly or your own), each with its own instructions.
- Signatures: save several and add the right one in one click, at the end or above the quoted email.
- AI providers: Claude (with an API key or your claude.ai account), ChatGPT, Gemini, Grok and Groq. New AI section in Settings, with "Test connection". API keys are stored encrypted on your PC.
- Update alerts: SomeMail checks for a new version when it opens and every 12 hours, and lets you know with a notification. It never downloads or installs anything by itself; you can turn it off.
- Alerts button next to "Add account" and Settings, with a counter and a menu listing alerts, such as an available update.
- Settings split into sections with a menu on the left: General, Appearance, Notifications, AI, Performance and About.
- Start menu shortcut for the portable exe, so SomeMail shows up in Windows search (Settings > General, on by default).
- About: icon, version, whether you're up to date, a button to check for updates, and buttons to report a problem or suggest an improvement by email.

#### Fixed
- Changing the theme no longer scrolls Settings back to the top.

### [1.0.0.1] - 2026-12-09

#### Added
- English interface. The app is available in English and Spanish; by default it follows the Windows language and you can change it in Settings.
- Custom icon per account: edit an account and pick any image. Gmail or Outlook is shown as a small badge on it.
- Put an account to sleep to free memory: "–" button on hover, or right-click > Put to sleep. Sleeping accounts show a moon and don't notify until you wake them.
- Window size and position are remembered between sessions.
- Accounts can be shown in the sidebar or as tabs at the top, like a browser (Settings > Appearance). Tabs also have a compact, icons-only mode.

#### Changed
- The window comes to the front when you open the app.
- Start with Windows from the portable exe: SomeMail copies itself to `%LOCALAPPDATA%\Programs\SomeMail`, so you can move or delete the downloaded exe. Opening a newer exe updates that copy, and turning the option off deletes it.
- Repository reorganized: app code in `SomeMail/` and the website in `docs/`. Binaries are published only in GitHub Releases.

### [1.0.0.0] - 2026-12-09

First release.

- Multiple Gmail and Outlook.com accounts, each with its own session, in a collapsible sidebar (Ctrl+1..9 to switch).
- Unread counter per account, on the taskbar, in the window title and in the system tray.
- New mail notifications, with the option to mute each account.
- Light, dark or system mode, and several color themes.
- Start with Windows, keep running in the tray when closed, and a global Ctrl+Alt+M shortcut to show or hide.
- External links in the default browser or in an internal window, and zoom per account.
- Automatic reload and cache cleanup.
- Portable exe and unsigned MSIX package.

## Español

### [1.1.0.0] - 2026-12-10

#### Añadido
- Panel de IA a la derecha del correo, con su propia conversación para cada cuenta. Se abre desde la franja de botones y se ensancha arrastrando su borde.
- Nuevo correo con IA: dile qué quieres contar y a quién, y te devuelve asunto y texto. Puedes pedirle cambios e insertarlo en el correo.
- Contestar con IA: con un correo abierto, escribe la idea y la IA prepara la respuesta; al insertarla se abre el «Responder» de la web.
- Explicar correo: un chat sobre el correo abierto. En Gmail lee el hilo entero, también los mensajes plegados.
- Perfiles de tono (Profesional, Amigable o los tuyos), cada uno con sus propias instrucciones.
- Firmas: guarda varias y añade la que toque con un clic, al final del texto o encima del correo citado.
- Proveedores de IA: Claude (con clave de API o con tu cuenta de claude.ai), ChatGPT, Gemini, Grok y Groq. Nueva sección IA en Configuración, con «Probar conexión». Las claves de API se guardan cifradas en tu PC.
- Aviso de actualizaciones: SomeMail comprueba si hay una versión nueva al abrirse y cada 12 horas, y te avisa con una notificación. Nunca descarga ni instala nada por su cuenta; se puede desactivar.
- Botón de Alertas junto a «Añadir cuenta» y Configuración, con un contador y un menú con las alertas, como una actualización disponible.
- Configuración por secciones con un menú a la izquierda: General, Aspecto, Notificaciones, IA, Rendimiento y Acerca de.
- Acceso directo en el menú Inicio con el exe portable, para que SomeMail salga en el buscador de Windows (Configuración > General, activado por defecto).
- Acerca de: icono, versión, si estás al día, botón para comprobar actualizaciones y botones para reportar un problema o sugerir una mejora por correo.

#### Corregido
- Cambiar el tema ya no devuelve arriba el scroll de Configuración.

### [1.0.0.1] - 2026-12-09

#### Añadido
- Interfaz en inglés. La app está en español e inglés; por defecto sigue el idioma de Windows y se puede cambiar en Configuración.
- Icono propio por cuenta: edita una cuenta y elige cualquier imagen. Gmail u Outlook se muestra en un pequeño distintivo encima.
- Poner una cuenta en reposo para liberar memoria: botón "–" al pasar el ratón, o clic derecho > Poner en reposo. Las cuentas en reposo muestran una luna y no avisan hasta que las despiertas.
- Se recuerdan el tamaño y la posición de la ventana entre sesiones.
- Las cuentas pueden ir en la barra lateral o como pestañas arriba, como en un navegador (Configuración > Aspecto). Las pestañas también tienen modo compacto, solo con iconos.

#### Cambiado
- La ventana se trae al frente al abrir la app.
- Iniciar con Windows con el exe portable: SomeMail se copia a `%LOCALAPPDATA%\Programs\SomeMail`, así que puedes mover o borrar el exe descargado. Al abrir un exe más nuevo la copia se actualiza, y al desactivar la opción se borra.
- Repositorio reorganizado: el código de la app en `SomeMail/` y la web en `docs/`. Los binarios se publican solo en GitHub Releases.

### [1.0.0.0] - 2026-12-09

Primera versión.

- Varias cuentas de Gmail y Outlook.com, cada una con su propia sesión, en una barra lateral plegable (Ctrl+1..9 para cambiar).
- Contador de no leídos por cuenta, en la barra de tareas, en el título de la ventana y en la bandeja del sistema.
- Notificaciones de correo nuevo, con opción de silenciar cada cuenta.
- Modo claro, oscuro o el del sistema, y varios temas de color.
- Iniciar con Windows, seguir en la bandeja al cerrar y atajo global Ctrl+Alt+M para mostrar u ocultar.
- Enlaces externos en el navegador predeterminado o en una ventana interna, y zoom por cuenta.
- Recarga automática y limpieza de caché.
- Exe portable y paquete MSIX sin firmar.

[1.1.0.0]: https://github.com/Zetasab/SomeMail/releases/tag/v1.1.0.0
[1.0.0.1]: https://github.com/Zetasab/SomeMail/releases/tag/v1.0.0.1
[1.0.0.0]: https://github.com/Zetasab/SomeMail/releases/tag/v1.0.0.0
