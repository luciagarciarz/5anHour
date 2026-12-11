// ============================================================================
// CLASE DE ENTRADA DE LA APLICACIÓN WINDOWS (App.xaml.cs)
// ============================================================================
// ¿QUÉ HACE ESTE ARCHIVO?
// Todo archivo '.xaml' (diseño visual) en WPF va acompañado de una pareja
// llamada '.xaml.cs' (conocida como "Code-Behind" o "Código detrás del diseño").
//
// Mientras que 'App.xaml' guarda los colores y fuentes globales, 'App.xaml.cs'
// es la clase C# que representa a la aplicación en ejecución dentro de Windows.
//
// Además, aquí registramos el 'AppUserModelID' (DNI oficial del programa en Windows)
// para que la Barra de Tareas y el Menú Inicio de Windows 10/11 reconozcan siempre
// a 5anHour como una aplicación de escritorio con identidad propia al anclarla.
// ============================================================================

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace FiveAnHourWindows;

public partial class App : System.Windows.Application
{
    // ID único oficial de 5anHour para el sistema operativo Windows (equivalente al 'applicationId' de Android)
    public const string AppId = "com.luciagarciarz.5anhour";

    // Señal compartida en Windows para que, al abrir una nueva instancia de 5anHour,
    // cualquier instancia anterior que estuviera en segundo plano borre su icono de la bandeja
    // limpiamente y se cierre antes de abrir la nueva ventana.
    private const string CloseOldInstanceEventName = @"Local\5anHour_CloseOldInstance_Event";
    private EventWaitHandle? _closeOldInstanceEvent;

    // Importación de la función nativa de Windows (shell32.dll) que registra el DNI de la app en la Barra de Tareas
    [DllImport("shell32.dll", SetLastError = true)]
    private static extern int SetCurrentProcessExplicitAppUserModelID([MarshalAs(UnmanagedType.LPWStr)] string appID);

    protected override void OnStartup(StartupEventArgs e)
    {
        try
        {
            // Registramos el ID antes de abrir la ventana para que la barra de tareas de Windows 11
            // agrupe correctamente el icono anclado y permita anclar/desanclar sin conflictos.
            SetCurrentProcessExplicitAppUserModelID(AppId);
        }
        catch
        {
            // Ignoramos si en algún entorno antiguo no estuviera disponible
        }

        // ====================================================================
        // CONTROL DE INSTANCIA ÚNICA (Cierra limpiamente la instancia anterior)
        // ====================================================================
        try
        {
            // 1. Si ya había otra copia de 5anHour abierta en segundo plano, le enviamos la orden
            //    de borrar su icono junto al reloj ('DisposeTrayIcon') y cerrarse limpiamente.
            if (EventWaitHandle.TryOpenExisting(CloseOldInstanceEventName, out EventWaitHandle? existingEvent))
            {
                existingEvent.Set();
                existingEvent.Dispose();
                Thread.Sleep(250); // Damos 250ms para que la copia anterior borre su icono de la bandeja
            }

            // 2. Red de seguridad: si quedara algún proceso '5anHour' antiguo colgado, lo cerramos
            int currentPid = Environment.ProcessId;
            foreach (var proc in Process.GetProcessesByName("5anHour"))
            {
                if (proc.Id != currentPid)
                {
                    try
                    {
                        proc.Kill();
                        proc.WaitForExit(300);
                    }
                    catch { }
                }
                proc.Dispose();
            }

            // 3. Creamos el receptor de señal en esta nueva instancia para que, si más adelante
            //    el usuario vuelve a abrir 5anHour, esta instancia limpie su icono y ceda el paso.
            _closeOldInstanceEvent = new EventWaitHandle(false, EventResetMode.AutoReset, CloseOldInstanceEventName);
            ThreadPool.RegisterWaitForSingleObject(
                _closeOldInstanceEvent,
                (_, _) =>
                {
                    Dispatcher.Invoke(() =>
                    {
                        if (Current?.MainWindow is MainWindow mainWin)
                        {
                            mainWin.ShutdownCleanlyFromOtherInstance();
                        }
                        else
                        {
                            Shutdown();
                        }
                    });
                },
                null,
                Timeout.Infinite,
                executeOnlyOnce: true
            );
        }
        catch
        {
        }

        base.OnStartup(e);

        // Parámetro opcional de pruebas (--test-toast) para disparar al instante la secuencia de avisos con vídeo.
        // Usamos Dispatcher.BeginInvoke porque StartupUri="MainWindow.xaml" crea MainWindow justo después de OnStartup.
        if (e.Args.Any(arg => string.Equals(arg, "--test-toast", StringComparison.OrdinalIgnoreCase)))
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (Current?.MainWindow is MainWindow mainWindow)
                {
                    mainWindow.TriggerTestNotification();
                }
            });
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _closeOldInstanceEvent?.Dispose();
        }
        catch
        {
        }

        base.OnExit(e);
    }
}
