// ============================================================================
// PROGRAMADOR DE ALARMAS HORARIAS EN SEGUNDO PLANO (Utils/AlarmScheduler.cs)
// ============================================================================
// ¿QUÉ HACE ESTE ARCHIVO?
// En tu proyecto de Android tenías dos archivos separados:
//   1. 'AlarmScheduler.kt' (que programaba la alarma para la siguiente hora en punto).
//   2. 'NotificationReceiver.kt' (que se despertaba al llegar la hora, comprobaba si el
//      día y la hora estaban dentro del horario elegido, y lanzaba la notificación).
//
// En Windows, 'AlarmScheduler.cs' hace el trabajo de ambos de forma nativa:
// - Mantiene un reloj interno ('DispatcherTimer') que comprueba la hora de Windows cada segundo.
// - En el instante exacto en que el reloj marca una hora en punto (Minuto = 00, Segundo = 00):
//   1) Verifica si la hora actual está dentro del rango [Inicio .. Final] (ej. 08:00 a 16:00).
//   2) Si está dentro del horario, reproduce el tono de Windows elegido y muestra la notificación
//      oficial "¡Hora de moverse!".
// ============================================================================

using System.IO;                // Librería para construir la ruta hacia los archivos .wav de C:\Windows\Media
using System.Media;             // Librería de Windows para reproducir audio WAV con SoundPlayer
using System.Windows.Threading; // Librería de WPF que incluye 'DispatcherTimer' (el cronómetro en segundo plano)

namespace FiveAnHourWindows.Utils;

public class AlarmScheduler
{
    // Referencia a las preferencias del usuario para leer las horas y ajustes actuales
    private readonly UserPreferences _userPreferences;

    // 'Action<string>' es un callback (igual que '(String) -> Unit' en Kotlin):
    // permite pedirle a MainWindow que dibuje la notificación emergente en la pantalla.
    private readonly Action<string> _onShowNotification;

    // Cronómetro interno que late cada 1 segundo sin bloquear ni ralentizar la ventana
    private readonly DispatcherTimer _timer;

    // Guarda el identificador de la última fecha y hora en que ya sonó la alarma
    // (por ejemplo: "2026-11-12-10"). Así garantizamos que a las 10:00:00 suene UNA sola vez
    // y no vuelva a sonar a las 10:00:01 ni a las 10:00:02.
    private string _lastTriggeredHourKey = string.Empty;

    /// <summary>
    /// Constructor: Configura el reloj interno para que revise la hora cada 1 segundo.
    /// </summary>
    public AlarmScheduler(UserPreferences userPreferences, Action<string> onShowNotification)
    {
        _userPreferences = userPreferences;
        _onShowNotification = onShowNotification;

        // Creamos el temporizador con un intervalo de 1 segundo
        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };

        // Conectamos cada "tic" del reloj con nuestra función 'OnTimerTick'
        _timer.Tick += OnTimerTick;
    }

    /// <summary>
    /// Pone en marcha la vigilancia de las horas en punto (equivalente a 'scheduleHourlyAlarms' en Android).
    /// </summary>
    public void ScheduleHourlyAlarms()
    {
        if (!_timer.IsEnabled)
        {
            _timer.Start();
        }
    }

    /// <summary>
    /// Detiene el reloj de alarmas cuando el usuario cierra completamente la aplicación.
    /// </summary>
    public void CancelAlarms()
    {
        _timer.Stop();
    }

    /// <summary>
    /// Se ejecuta automáticamente cada segundo para vigilar si hemos llegado a una hora en punto (:00:00).
    /// </summary>
    private void OnTimerTick(object? sender, EventArgs e)
    {
        // Leemos la fecha y hora exacta actual del reloj de Windows
        DateTime now = DateTime.Now;

        // REGLA DE ORO DE 5anHour: Solo avisamos en las horas en punto (minuto 0).
        // Permitimos un margen de los 2 primeros segundos (00, 01, 02) por si el procesador
        // estaba ocupado en el milisegundo exacto del segundo 00.
        if (now.Minute != 0 || now.Second > 2)
        {
            return;
        }

        // Construimos una etiqueta única para esta hora concreta (Año-Mes-Día-Hora)
        string currentHourKey = $"{now:yyyy-MM-dd-HH}";
        if (_lastTriggeredHourKey == currentHourKey)
        {
            return; // Ya hemos avisado en esta hora en punto; salimos para no repetir el aviso
        }
        _lastTriggeredHourKey = currentHourKey;

        // 1. Leemos la hora actual (0..23) y las horas de Inicio y Final configuradas por el usuario
        int currentHour = now.Hour;
        int startHour = ParseHour(_userPreferences.GetStartTime(), 8);
        int endHour = ParseHour(_userPreferences.GetEndTime(), 16);

        // 2. Si la hora actual está fuera del intervalo activo (por ejemplo, antes de las 08:00 o después de las 16:00), no avisamos
        if (currentHour < startHour || currentHour > endHour)
        {
            return;
        }

        // 3. ¡Estamos en una hora en punto dentro del horario configurado!
        // Lanzamos el aviso ultra-minimalista oficial "¡Hora de moverse!"
        TriggerNotification("¡Hora de moverse!");
    }

    /// <summary>
    /// Reproduce el sonido de notificación (si el interruptor de Sonido está en ON) y muestra la ventana de aviso.
    /// </summary>
    public void TriggerNotification(string title)
    {
        if (_userPreferences.IsSoundEnabled())
        {
            PlaySelectedSound(_userPreferences.GetNotificationSoundUri());
        }

        _onShowNotification(title);
    }

    /// <summary>
    /// Reproduce directamente el archivo de audio oficial (.wav) de la carpeta C:\Windows\Media\
    /// mediante SoundPlayer para que suene siempre a través del canal de audio de 5anHour,
    /// incluso cuando Windows 11 tiene silenciados los sonidos clásicos del esquema del sistema.
    /// </summary>
    public static void PlaySelectedSound(string? soundKey)
    {
        try
        {
            string mediaDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media");

            string wavFileName = soundKey switch
            {
                "Exclamation" => "Windows Notify Calendar.wav",
                "Hand" => "Alarm01.wav",
                "Question" => "Windows Notify Messaging.wav",
                _ => "Windows Notify System Generic.wav"
            };

            string fullWavPath = Path.Combine(mediaDir, wavFileName);

            // Si por algún motivo no existiera ese archivo concreto, usamos 'notify.wav' como respaldo universal
            if (!File.Exists(fullWavPath))
            {
                fullWavPath = Path.Combine(mediaDir, "notify.wav");
            }

            if (File.Exists(fullWavPath))
            {
                var player = new SoundPlayer(fullWavPath);
                player.Play();
            }
            else
            {
                SystemSounds.Asterisk.Play();
            }
        }
        catch
        {
            // Si el PC no tiene altavoces o auriculares conectados, evitamos cualquier error
        }
    }

    /// <summary>
    /// Extrae el número de hora (0..23) de un texto con formato "HH:mm" (ej. de "08:00" devuelve el entero 8).
    /// </summary>
    private static int ParseHour(string timeString, int fallbackHour)
    {
        if (string.IsNullOrWhiteSpace(timeString))
            return fallbackHour;

        // Cortamos el texto por los dos puntos ':' -> ["08", "00"]
        string[] parts = timeString.Split(':');
        if (parts.Length > 0 && int.TryParse(parts[0], out int hour))
        {
            return Math.Clamp(hour, 0, 23);
        }
        return fallbackHour;
    }
}
