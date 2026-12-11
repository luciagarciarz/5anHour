<div align="center">
  
  <br>
  <br>
  <img src="Assets/Images/icono_app.png" alt="Logo de 5anHour" width="96" />
  <br>
  <br>
  <p><strong>Muévete 5 minutos cada hora mientras trabajas</strong></p>
  <p>Aplicación de escritorio nativa, ligera y sin distracciones para recordar tus pausas activas frente al ordenador</p>
</div>

<br>


## ¿Qué es 5anHour?

Pasar horas seguidas delante de la pantalla pasa factura. **5anHour** te avisa una vez cada hora dentro de tu horario de trabajo para que dediques unos minutos a estirarte y moverte con ejercicios guiados, sin interrumpir tu flujo más de lo necesario.

<br>

## Funcionalidades

- **Recordatorios horarios configurables**: define tu franja horaria de inicio y fin para recibir avisos solo cuando estás frente al PC.
- **5 ejercicios guiados en vídeo**: clips MP4 integrados directamente en la aplicación, listos para reproducirse sin conexión a internet.
- **Bandeja del sistema (*System Tray*)**: al cerrar la ventana, la app sigue funcionando discretamente junto al reloj de Windows.
- **Inicio automático con Windows**: opción para activarla automáticamente al encender el equipo.
- **Sonidos nativos e interruptor de silencio**: utiliza tonos de Windows e incluye un control rápido para silenciar los avisos.
- **100 % offline y portable**: funciona en un único ejecutable (`5anHour.exe`), sin instaladores, sin cuentas y sin anuncios.

<br>

## Vista previa

<div align="center">
  <table>
    <tr>
      <td align="center">
        <strong>Ventana principal</strong><br /><br />
        <img src="docs/toast.png.jpg" alt="Ventana principal de 5anHour" width="360" />
      </td>
      <td align="center">
        <strong>Notificación de aviso</strong><br /><br />
        <img src="docs/notification.jpg" alt="Notificación de aviso de 5anHour" width="360" />
      </td>
    </tr>
  </table>
</div>

<br>

## Uso

### Para usuarios

1. Descarga `5anHour.exe` desde la sección de **Releases** (o utiliza el ejecutable portable generado en `publish/`).
2. Haz doble clic en `5anHour.exe` para abrir la aplicación; no requiere instalación.
3. Tus preferencias se guardan localmente en `%LocalAppData%\5anHour\5anhour_user_prefs.json`.

<br>

### Para desarrolladores

<br>

**Requisitos**: Windows 10/11 y [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0).

1. Ejecutar en modo desarrollo:

```powershell
dotnet run
```

2. Generar el ejecutable portable único (`publish/5anHour.exe`):

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeAllContentForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o publish
```

<br>

## Licencia y derechos de autor

<br>

**Todos los derechos reservados.**

Este repositorio y su código fuente se publican únicamente con fines de visualización. Queda prohibida la copia, modificación, redistribución, uso comercial o monetización total o parcial de este software sin autorización previa y por escrito de la autora.
