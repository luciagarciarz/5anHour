// ============================================================================
// GESTOR DE MEMORIA PERMANENTE EN WINDOWS (Utils/UserPreferences.cs)
// ============================================================================
// ¿QUÉ HACE ESTE ARCHIVO?
// Es la traducción exacta 1:1 de 'UserPreferences.kt' de tu proyecto de Android.
//
// - En Android usabas 'SharedPreferences' (que guardaba un archivo interno en el móvil).
// - En Windows guardamos un archivo de texto estructurado en formato JSON dentro de la
//   carpeta oficial que Microsoft reserva para los datos de cada aplicación:
//   C:\Users\<TuUsuario>\AppData\Local\5anHour\5anhour_user_prefs.json
//
// Así, aunque el usuario cierre 5anHour o apague el ordenador, cuando vuelva a
// abrirlo recordará si ya vio el Onboarding, su hora de inicio y final, el modo
// oscuro, el tono elegido y los interruptores de sonido y arranque con el sistema.
// ============================================================================

using System.IO;        // Librería de .NET para leer y escribir archivos y carpetas en el disco duro
using System.Text.Json; // Librería oficial de .NET para convertir objetos de C# a texto JSON y viceversa
using Microsoft.Win32;  // Librería oficial de Windows para registrar el arranque automático en el Registro (HKCU\...\Run)

namespace FiveAnHourWindows.Utils;

/// <summary>
/// UserPrefsData: Molde o plantilla de datos que representa lo que guardamos en el archivo JSON.
/// Equivalente a una 'data class' en Kotlin o a una 'interface' en TypeScript.
/// </summary>
public class UserPrefsData
{
    // ¿Ya completó las 5 pantallas de bienvenida? (Por defecto: false)
    public bool OnboardingCompleted { get; set; } = false;

    // Hora de inicio del intervalo activo en formato 24h (Por defecto: "08:00")
    public string StartTime { get; set; } = "08:00";

    // Hora final del intervalo activo en formato 24h (Por defecto: "16:00")
    public string EndTime { get; set; } = "16:00";

    // Interruptor de Sonido activado/desactivado (Por defecto: true)
    public bool SoundEnabled { get; set; } = true;

    // Interruptor del Modo Oscuro en el menú de Ajustes (Por defecto: false = Modo Claro)
    public bool DarkModeEnabled { get; set; } = false;

    // Identificador interno del sonido del sistema Windows seleccionado (Por defecto: "Asterisk")
    public string? SoundUri { get; set; } = "Asterisk";

    // Nombre visible del tono de notificación (Por defecto: "Predeterminado")
    public string SoundTitle { get; set; } = "Predeterminado";

    // Iniciar 5anHour automáticamente al encender e iniciar sesión en Windows (Por defecto: true)
    public bool StartWithSystemEnabled { get; set; } = true;
}

/// <summary>
/// UserPreferences: Clase encargada de leer y guardar en el disco duro del PC.
/// Tiene exactamente los mismos nombres de funciones ('GetStartTime', 'SetStartTime', etc.)
/// que tienes en 'UserPreferences.kt' de Android para que el código sea idéntico.
/// </summary>
public class UserPreferences
{
    // Variable privada ('readonly' = 'val' en Kotlin) que guarda la ruta completa al archivo JSON
    private readonly string _prefsFilePath;

    // Variable en memoria con los datos actuales del usuario
    private UserPrefsData _data;

    /// <summary>
    /// Constructor: Se ejecuta automáticamente cuando hacemos 'new UserPreferences()'.
    /// Busca (o crea) la carpeta 'AppData\Local\5anHour' y carga los datos guardados.
    /// </summary>
    public UserPreferences()
    {
        // Obtiene la ruta C:\Users\<usuario>\AppData\Local y le añade la subcarpeta "5anHour"
        string appDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "5anHour"
        );

        // Crea la carpeta en el disco si aún no existía (si ya existe, no hace nada ni da error)
        Directory.CreateDirectory(appDataFolder);

        // Ruta final del archivo: ...\AppData\Local\5anHour\5anhour_user_prefs.json
        _prefsFilePath = Path.Combine(appDataFolder, "5anhour_user_prefs.json");

        // Carga los datos desde el disco duro (o los valores por defecto si es la primera vez)
        _data = LoadFromDisk();
    }

    /// <summary>
    /// Lee el archivo JSON del disco duro y lo convierte de nuevo en un objeto 'UserPrefsData'.
    /// </summary>
    private UserPrefsData LoadFromDisk()
    {
        try
        {
            // Comprueba si el archivo ya existe en el ordenador
            if (File.Exists(_prefsFilePath))
            {
                // Lee todo el texto del archivo
                string json = File.ReadAllText(_prefsFilePath);

                // 'Deserialize' traduce el texto JSON a nuestro objeto C# 'UserPrefsData'
                var loaded = JsonSerializer.Deserialize<UserPrefsData>(json);
                if (loaded != null)
                {
                    return loaded;
                }
            }
        }
        catch
        {
            // Bloque 'catch' de seguridad: si alguien editó el archivo a mano y lo rompió,
            // evitamos que el programa se cierre y devolvemos una configuración limpia por defecto.
        }

        return new UserPrefsData();
    }

    /// <summary>
    /// Guarda inmediatamente los datos actuales en el archivo JSON del disco duro.
    /// Es el equivalente a 'prefs.edit { ... }' en tu app de Android.
    /// </summary>
    private void SaveToDisk()
    {
        try
        {
            // 'WriteIndented = true' formatea el JSON con saltos de línea para que sea fácil de leer si lo abres en el Bloc de Notas
            var options = new JsonSerializerOptions { WriteIndented = true };

            // 'Serialize' convierte nuestro objeto C# a texto JSON
            string json = JsonSerializer.Serialize(_data, options);

            // Escribe el texto en el archivo del disco duro
            File.WriteAllText(_prefsFilePath, json);
        }
        catch
        {
            // Evita fallos si otro proceso del sistema está leyendo el archivo en ese milisegundo
        }
    }

    // === 1. ONBOARDING ===
    /// <summary>
    /// Consulta si el usuario ya completó el Onboarding de 5 pantallas.
    /// </summary>
    public bool IsOnboardingCompleted() => _data.OnboardingCompleted;

    /// <summary>
    /// Guarda permanentemente que el Onboarding ya se ha completado.
    /// </summary>
    public void SetOnboardingCompleted(bool completed)
    {
        _data.OnboardingCompleted = completed;
        SaveToDisk();
    }

    // === 2. INTERVALO DE HORAS (INICIO Y FINAL) ===
    /// <summary>
    /// Devuelve la hora de inicio guardada en memoria (o "08:00" si estuviera vacía).
    /// </summary>
    public string GetStartTime() => string.IsNullOrWhiteSpace(_data.StartTime) ? "08:00" : _data.StartTime;

    /// <summary>
    /// Guarda la nueva hora de inicio elegida en la ruleta 24h.
    /// </summary>
    public void SetStartTime(string time)
    {
        _data.StartTime = time;
        SaveToDisk();
    }

    /// <summary>
    /// Devuelve la hora final guardada en memoria (o "16:00" si estuviera vacía).
    /// </summary>
    public string GetEndTime() => string.IsNullOrWhiteSpace(_data.EndTime) ? "16:00" : _data.EndTime;

    /// <summary>
    /// Guarda la nueva hora final elegida en la ruleta 24h.
    /// </summary>
    public void SetEndTime(string time)
    {
        _data.EndTime = time;
        SaveToDisk();
    }

    // === 3. SONIDO ===
    /// <summary>
    /// Devuelve si el interruptor de Sonido está encendido.
    /// </summary>
    public bool IsSoundEnabled() => _data.SoundEnabled;

    /// <summary>
    /// Guarda el estado encendido/apagado del interruptor de Sonido.
    /// </summary>
    public void SetSoundEnabled(bool enabled)
    {
        _data.SoundEnabled = enabled;
        SaveToDisk();
    }

    // === 4. MODO OSCURO ===
    /// <summary>
    /// Devuelve si el Modo Oscuro está activado.
    /// </summary>
    public bool IsDarkModeEnabled() => _data.DarkModeEnabled;

    /// <summary>
    /// Guarda el estado del Modo Oscuro en disco.
    /// </summary>
    public void SetDarkModeEnabled(bool enabled)
    {
        _data.DarkModeEnabled = enabled;
        SaveToDisk();
    }

    // === 5. TONO DE NOTIFICACIÓN NATIVO ===
    /// <summary>
    /// Devuelve la clave del sonido de sistema de Windows seleccionado.
    /// </summary>
    public string? GetNotificationSoundUri() => _data.SoundUri;

    /// <summary>
    /// Devuelve el nombre legible del tono (ej. "Predeterminado", "Aviso suave").
    /// </summary>
    public string GetNotificationSoundTitle() =>
        string.IsNullOrWhiteSpace(_data.SoundTitle) ? "Predeterminado" : _data.SoundTitle;

    /// <summary>
    /// Guarda tanto la clave del sonido como su nombre legible.
    /// </summary>
    public void SetNotificationSound(string? uri, string title)
    {
        _data.SoundUri = uri;
        _data.SoundTitle = title;
        SaveToDisk();
    }

    // === 6. INICIAR AUTOMÁTICAMENTE CON EL SISTEMA WINDOWS ===
    private const string WindowsRunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string WindowsRunAppName = "5anHour";

    /// <summary>
    /// Devuelve si la opción de iniciar automáticamente al arrancar Windows está activada.
    /// </summary>
    public bool IsStartWithSystemEnabled() => _data.StartWithSystemEnabled;

    /// <summary>
    /// Guarda la preferencia en disco y registra o elimina el programa del arranque de Windows.
    /// </summary>
    public void SetStartWithSystemEnabled(bool enabled)
    {
        _data.StartWithSystemEnabled = enabled;
        SaveToDisk();
        SyncWindowsStartupRegistry(enabled);
    }

    /// <summary>
    /// Escribe o borra la clave '5anHour' en el Registro oficial de inicio de usuario de Windows:
    /// HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run
    /// (Es el mismo sitio donde se registran Spotify, Discord o Microsoft Teams para arrancar con el PC).
    /// </summary>
    public void SyncWindowsStartupRegistry(bool enabled)
    {
        try
        {
            using RegistryKey? runKey = Registry.CurrentUser.OpenSubKey(WindowsRunRegistryPath, writable: true);
            if (runKey == null)
            {
                return;
            }

            if (enabled)
            {
                // Obtiene la ruta exacta del ejecutable '5anHour.exe' actual
                string? exePath = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(exePath))
                {
                    // Guardamos la ruta entre comillas para que Windows la abra al iniciar sesión
                    runKey.SetValue(WindowsRunAppName, $"\"{exePath}\"");
                }
            }
            else
            {
                // Si el usuario apaga el interruptor, eliminamos la entrada de arranque automático
                runKey.DeleteValue(WindowsRunAppName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // Evita cierres si algún antivirus bloquea temporalmente la escritura en el Registro
        }
    }
}
