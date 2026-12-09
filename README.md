# SomeMail

App de escritorio para Windows que junta tus cuentas de correo web (Gmail y Outlook.com) en una sola ventana.
Cada cuenta va en su pestaña de la barra lateral, con su propia sesión, y sigue activa en segundo plano para avisarte de correo nuevo.

## Funciones

- Varias cuentas de Gmail y Outlook.com, cada una con su sesión independiente. Ctrl+1..9 para cambiar de cuenta.
- Contador de no leídos por cuenta, en la barra de tareas, en el título de la ventana y en la bandeja del sistema.
- Notificaciones de correo nuevo, con opción de silenciar cada cuenta.
- Modo claro, oscuro o el del sistema, y varios temas de color.
- Iniciar con Windows, seguir en la bandeja al cerrar y atajo global Ctrl+Alt+M para mostrar u ocultar.
- Enlaces externos en el navegador predeterminado o en una ventana interna, y zoom por cuenta.
- Sin servidores propios, sin telemetría y sin OAuth: todo va por las webs oficiales con tu sesión.

## Descarga

Descarga la última versión desde [Releases](https://github.com/Zetasab/SomeMail/releases). Hay dos opciones:

- **`SomeMail.exe`**: exe portable, sin instalar nada. La primera vez Windows puede mostrar el aviso de SmartScreen
  ("Más información" > "Ejecutar de todas formas") porque no está firmado con un certificado comercial.
- **`SomeMail_x.y.z.w_x64.msix`**: paquete de instalación **sin firmar**. Para instalarlo tienes que firmarlo con tu
  propio certificado; los pasos están en el `readme` de cada release.

Las dos llevan todo lo necesario (no hace falta instalar .NET).

### Requisitos

- Windows 10 1809 o posterior, o Windows 11, de 64 bits.
- Microsoft Edge WebView2 Runtime (ya viene con Windows 11 y con Windows 10 actualizado; si falta, la app avisa al arrancar).

Tus cuentas y ajustes se guardan en `%LOCALAPPDATA%\MiCorreo`.

## Compilar desde el código

Necesitas el SDK de .NET 10.

```powershell
git clone https://github.com/Zetasab/SomeMail.git
cd SomeMail
dotnet run --project SomeMail
```

Exe portable en un solo archivo:

```powershell
dotnet publish SomeMail\SomeMail.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

Paquete MSIX (necesita el Windows SDK; con `-NoSign` lo deja sin firmar):

```powershell
powershell -ExecutionPolicy Bypass -File SomeMail\packaging\Build-Msix.ps1 -NoSign
```

## Estructura del repositorio

- `SomeMail/`: el código de la app (C#, .NET 10, WPF y WebView2) y los scripts de empaquetado (`packaging/`).
- `docs/`: la web del proyecto (GitHub Pages).
