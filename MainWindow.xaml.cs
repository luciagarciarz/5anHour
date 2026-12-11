// ============================================================================
// CÓDIGO PRINCIPAL DE LA VENTANA DE 5anHour (MainWindow.xaml.cs)
// ============================================================================
// ¿QUÉ HACE ESTE ARCHIVO?
// Es el "Cerebro" visual de 5anHour en Windows (equivalente a la unión de
// MainActivity.kt, OnboardingScreen.kt, HomeScreen.kt y AboutScreen.kt en Android).
//
// ¿POR QUÉ TERMINA EN '.xaml.cs'?
// En WPF cada ventana se divide en dos mitades:
//   1. 'MainWindow.xaml'    -> Dibuja la estructura visual (las cajas, textos y bordes).
//   2. 'MainWindow.xaml.cs' -> Este archivo en C#, que programa qué pasa cuando haces
//                              clic en cada botón, cambia el Modo Oscuro o salta la alarma.
//
// Además, incluye una función exclusiva de los programas nativos de Windows:
// - Icono en la Bandeja del Sistema ('NotifyIcon', junto al reloj de Windows abajo a la derecha).
//   Cuando el usuario pulsa la 'X' de la ventana, 5anHour NO se apaga: se esconde en la
//   bandeja del sistema para seguir avisándole puntualmente a cada hora en punto (:00:00).
// ============================================================================

using System.ComponentModel;        // Para detectar el evento 'CancelEventArgs' al cerrar la ventana con la 'X'
using System.Diagnostics;           // Para abrir enlaces externos (Play Store / correo) en el navegador con 'Process.Start'
using System.IO;                    // Para construir rutas de archivos ('Path.Combine') y comprobar si existen ('File.Exists')
using System.Windows;               // Librería base de ventanas de WPF ('Window', 'Visibility', 'Thickness')
using System.Windows.Controls;      // Controles visuales de WPF ('Border', 'TextBlock', 'MediaElement', 'Grid')
using System.Windows.Input;         // Eventos de ratón ('MouseButtonEventArgs', 'MouseWheelEventArgs', 'Cursors')
using System.Windows.Media;         // Colores y brochas de pintura ('SolidColorBrush', 'Stretch')
using System.Windows.Media.Animation; // Animaciones de opacidad y vibración ('DoubleAnimation')
using System.Windows.Threading;     // Temporizadores ('DispatcherTimer')
using FiveAnHourWindows.Controls;   // Nuestros controles propios ('RectangularSwitch', 'NotificationToastWindow')
using FiveAnHourWindows.Utils;      // Nuestros gestores ('UserPreferences', 'AlarmScheduler')
using Brushes = System.Windows.Media.Brushes; // Desambigua 'Brushes' para usar siempre el de WPF
using Forms = System.Windows.Forms; // Alias para usar 'NotifyIcon' (el icono de la bandeja del reloj de Windows)

namespace FiveAnHourWindows;

/// <summary>
/// OnboardingPageData: Modelo de datos que representa cada una de las 5 páginas de bienvenida.
/// En C#, la palabra clave 'record' es el equivalente exacto a 'data class' en Kotlin.
/// </summary>
public record OnboardingPageData(
    string? Title,                 // Título grande opcional en verde (Pantalla 1: "¡Hola!")
    string? IconSymbol,            // Icono grande en verde (Pantallas 2, 4 y 5: ♥, ⚡, ⏰)
    string Description,            // Párrafo explicativo centrado
    bool IsExercisePage = false,   // True en la Pantalla 3 (carrusel horizontal con los 5 vídeos)
    bool IsLastPage = false        // True en la Pantalla 5 (muestra el botón "¡Vamos!" en vez de la flecha)
);

public partial class MainWindow : Window
{
    // ========================================================================
    // PALETA DE COLORES ADAPTATIVA (MODO CLARO / MODO OSCURO)
    // Idéntica a las líneas 225-228 de HomeScreen.kt en tu proyecto Android:
    //   val screenBgColor = if (isDarkModeEnabled) Color(0xFF121212) else Color(0xFFF7F8F9)
    //   val cardBgColor   = if (isDarkModeEnabled) Color(0xFF1E1E1E) else Color.White
    //   val textColor     = if (isDarkModeEnabled) Color.White else Color.Black
    //   val timeBoxBgColor= if (isDarkModeEnabled) Color(0xFF2D2D2D) else Color.White
    // ========================================================================
    private static readonly SolidColorBrush EmeraldBrush = CreateBrush("#0CBC8C");
    private static readonly SolidColorBrush LightScreenBgBrush = CreateBrush("#F7F8F9");
    private static readonly SolidColorBrush DarkScreenBgBrush = CreateBrush("#121212");
    private static readonly SolidColorBrush LightCardBgBrush = CreateBrush("#FFFFFF");
    private static readonly SolidColorBrush DarkCardBgBrush = CreateBrush("#1E1E1E");
    private static readonly SolidColorBrush LightTimeBoxBgBrush = CreateBrush("#FFFFFF");
    private static readonly SolidColorBrush DarkTimeBoxBgBrush = CreateBrush("#2D2D2D");
    private static readonly SolidColorBrush LightTextBrush = CreateBrush("#000000");
    private static readonly SolidColorBrush DarkTextBrush = CreateBrush("#FFFFFF");
    private static readonly SolidColorBrush LightToastBgBrush = CreateBrush("#E6222222");
    private static readonly SolidColorBrush DarkToastBgBrush = CreateBrush("#E6FFFFFF");

    // Instancias de nuestros gestores de memoria en disco y reloj de alarmas
    private readonly UserPreferences _userPreferences;
    private readonly AlarmScheduler _alarmScheduler;

    // Icono nativo en la bandeja del reloj de Windows (System Tray)
    private Forms.NotifyIcon? _trayIcon;

    // Bandera que distingue si el usuario pulsó la 'X' de la ventana (minimizar al reloj)
    // o si pulsó "Salir completamente" en el menú clic derecho del icono del reloj.
    private bool _isExplicitExit = false;

    // Variables de estado de la interfaz (equivalentes a 'remember { mutableStateOf(...) }' en Compose)
    private int _currentOnboardingIndex = 0;

    // Listas de referencias a controles generados por código para poder cambiarles el color en Modo Oscuro
    private readonly List<TextBlock> _exerciseRowTexts = new();
    private readonly List<MediaElement> _onboardingVideoPlayers = new();

    // Variables de estado de la ruleta vertical 24h (WheelTimePickerDialog)
    private bool _isEditingStartTime = true; // True si estamos editando "Inicio", False si editamos "Final"
    private int _wheelHour = 8;              // Hora actualmente centrada en la ruleta (0..23)
    private int _wheelMinute = 0;            // Minuto actualmente centrado en la ruleta (0..59)

    // Temporizador para ocultar automáticamente el mensaje Toast inferior tras 3 segundos
    private readonly DispatcherTimer _inAppToastTimer;

    // Control de la secuencia de avisos flotantes con vídeo (1..5) para poder cancelarla si se cierra o llega otra alarma
    private NotificationToastWindow? _activeDesktopToast;
    private int _desktopToastSequenceId;

    // Lista estática con el contenido de las 5 pantallas del Onboarding (idéntica a OnboardingScreen.kt)
    private readonly List<OnboardingPageData> _onboardingPages = new()
    {
        // Pantalla 1
        new OnboardingPageData(
            Title: "¡Hola!",
            IconSymbol: null,
            Description: "Te damos la bienvenida a 5anHour, la aplicación que te recordará cada hora hacer 5 ejercicios básicos de movimiento y que no te olvides de levantarte de la silla."
        ),
        // Pantalla 2
        new OnboardingPageData(
            Title: null,
            IconSymbol: "♥",
            Description: "5anHour es una aplicación muy sencilla: simplemente memoriza los 5 ejercicios que proponemos y realízalos cada hora en cualquier momento y en cualquier lugar."
        ),
        // Pantalla 3 (Carrusel con los 5 vídeos de ejercicios en bucle)
        new OnboardingPageData(
            Title: null,
            IconSymbol: null,
            Description: "",
            IsExercisePage: true
        ),
        // Pantalla 4
        new OnboardingPageData(
            Title: null,
            IconSymbol: "⚡",
            Description: "¿Por qué estos ejercicios? Hemos realizado esta selección basándonos en su simplicidad y efectividad a la hora de comprobar los resultados."
        ),
        // Pantalla 5
        new OnboardingPageData(
            Title: null,
            IconSymbol: "⏰",
            Description: "Simplemente ajusta el rango de horas de notificación y... ¡muévete!",
            IsLastPage: true
        )
    };

    // Lista oficial de los 5 ejercicios con el nombre completo, título corto para el carrusel y archivo MP4
    private readonly List<(string Name, string ShortTitle, string VideoFile)> _exercises = new()
    {
        ("Rotación de cuello", "1. Rotación de cuello", "ejercicio_1.mp4"),
        ("Rotación de brazos", "2. Rotación de brazos", "ejercicio_2.mp4"),
        ("Rotación de cintura", "3. Rotación de cintura", "ejercicio_3.mp4"),
        ("Rotación de piernas y cadera", "4. Rotación de piernas", "ejercicio_4.mp4"),
        ("Caminar / subir o bajar escaleras", "5. Caminar / escaleras", "ejercicio_5.mp4")
    };

    // Lista de tonos de notificación nativos de Windows disponibles al pulsar en "🎵 Predeterminado"
    private readonly List<(string Key, string Title)> _soundOptions = new()
    {
        ("Asterisk", "Predeterminado"),
        ("Exclamation", "Aviso suave"),
        ("Hand", "Campana intensa"),
        ("Question", "Melodía de aviso")
    };

    /// <summary>
    /// Constructor de MainWindow: Es el equivalente a 'onCreate()' en 'MainActivity.kt'.
    /// Se ejecuta nada más abrirse la ventana de 5anHour.
    /// </summary>
    public MainWindow()
    {
        // 'InitializeComponent()' lee todo el archivo 'MainWindow.xaml' y construye los controles visuales
        InitializeComponent();

        // 1. Inicializar el gestor de preferencias guardadas en disco (AppData\Local\5anHour)
        _userPreferences = new UserPreferences();

        // 2. Configurar el temporizador de 3 segundos para los mensajes Toast internos
        _inAppToastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _inAppToastTimer.Tick += (_, _) =>
        {
            _inAppToastTimer.Stop();
            InAppToastBorder.Visibility = Visibility.Collapsed;
        };

        // 3. Inicializar el programador de alarmas horarias en segundo plano
        _alarmScheduler = new AlarmScheduler(_userPreferences, ShowDesktopNotification);

        // 4. Crear el icono en la bandeja del sistema de Windows (junto al reloj)
        InitializeSystemTray();

        // 5. Generar la lista de Ejercicios, el Carrusel del Onboarding y los Tonos
        BuildExercisesList();
        BuildOnboardingCarousel();
        BuildSoundOptionsList();

        // 6. Volcar en la interfaz visual los valores guardados en memoria (horas, días, switches, modo oscuro)
        LoadUserPreferencesIntoUi();

        // 7. Decidir qué pantalla mostrar al arrancar (idéntico a MainActivity.kt líneas 50-89):
        //    - Si ya completó el Onboarding anteriormente -> abre directamente la pantalla HOME, activa las alarmas
        //      y, de forma aleatoria (25% de probabilidad = 1 de cada 4 aperturas), muestra la ventana
        //      modal de "Ayúdanos a mejorar" con animación Pop-in para no resultar repetitivo.
        //    - Si es la primera vez que abre la app -> muestra el Onboarding de 5 pasos.
        if (_userPreferences.IsOnboardingCompleted())
        {
            ShowHomeScreen();
            _alarmScheduler.ScheduleHourlyAlarms();

            if (Random.Shared.Next(4) == 0)
            {
                ShowSupportOverlayAnimated(withStartupDelay: true);
            }
        }
        else
        {
            ShowOnboardingScreen();
        }
    }

    // ========================================================================
    // 1. BANDEJA DEL SISTEMA DE WINDOWS (SYSTEM TRAY)
    // ========================================================================
    /// <summary>
    /// Coloca el icono oficial de 5anHour abajo a la derecha en la barra de tareas de Windows (junto al reloj).
    /// </summary>
    private void InitializeSystemTray()
    {
        try
        {
            // Buscamos el archivo 'icono_app.ico' en la carpeta del ejecutable
            string iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "Images", "icono_app.ico");
            _trayIcon = new Forms.NotifyIcon
            {
                Text = "5anHour - Muévete 5 minutos cada hora",
                Visible = true
            };

            if (File.Exists(iconPath))
            {
                _trayIcon.Icon = new System.Drawing.Icon(iconPath);
            }

            // Al hacer doble clic en el icono pequeño junto al reloj de Windows, se restaura la ventana principal
            _trayIcon.DoubleClick += (_, _) => RestoreWindowFromTray();

            // Menú desplegable al hacer clic derecho sobre el icono junto al reloj de Windows
            var contextMenu = new Forms.ContextMenuStrip();
            contextMenu.Items.Add("Abrir 5anHour", null, (_, _) => RestoreWindowFromTray());
            contextMenu.Items.Add("🔔 Probar notificación ahora", null, (_, _) =>
            {
                // Permite probar en cualquier momento el sonido y la tarjeta flotante "¡Hora de moverse!"
                Dispatcher.Invoke(() => _alarmScheduler.TriggerNotification("¡Hora de moverse!"));
            });
            contextMenu.Items.Add(new Forms.ToolStripSeparator());
            contextMenu.Items.Add("Salir completamente", null, (_, _) =>
            {
                // Marca que el usuario sí quiere cerrar el programa del todo y apagar las alarmas
                _isExplicitExit = true;
                Dispatcher.Invoke(Close);
            });

            _trayIcon.ContextMenuStrip = contextMenu;

            // Garantizamos que si la aplicación se cierra o reinicia, el icono de la bandeja
            // se borre limpiamente de Windows para no dejar iconos "fantasma" acumulados.
            if (System.Windows.Application.Current != null)
            {
                System.Windows.Application.Current.Exit += (_, _) => DisposeTrayIcon();
            }
            AppDomain.CurrentDomain.ProcessExit += (_, _) => DisposeTrayIcon();
        }
        catch
        {
            // Si algún entorno restringe la bandeja del sistema, la ventana funciona con normalidad
        }
    }

    /// <summary>
    /// Oculta y libera el icono de la bandeja del sistema para que no queden iconos residuales junto al reloj.
    /// </summary>
    private void DisposeTrayIcon()
    {
        try
        {
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
        }
        catch
        {
        }
    }

    /// <summary>
    /// Se llama cuando el usuario abre una nueva instancia de 5anHour: borra inmediatamente el icono
    /// de la bandeja de esta instancia antigua y cierra el proceso sin quedarse en segundo plano.
    /// </summary>
    public void ShutdownCleanlyFromOtherInstance()
    {
        _isExplicitExit = true;
        _alarmScheduler.CancelAlarms();
        DisposeTrayIcon();
        System.Windows.Application.Current.Shutdown();
    }

    /// <summary>
    /// Vuelve a mostrar la ventana principal en pantalla cuando estaba escondida en la bandeja del reloj.
    /// </summary>
    public void RestoreWindowFromTray(bool showSupportModal = false)
    {
        Dispatcher.Invoke(() =>
        {
            Show();
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }

            // Truco estándar de WPF para forzar que Windows traiga la ventana al primer plano
            Topmost = true;
            Activate();
            Topmost = false;
            Focus();

            if (showSupportModal && _userPreferences.IsOnboardingCompleted() && Random.Shared.Next(4) == 0)
            {
                ShowSupportOverlayAnimated(withStartupDelay: false);
            }
        });
    }

    /// <summary>
    /// Se ejecuta cuando el usuario pulsa la 'X' roja de arriba a la derecha de la ventana de Windows.
    /// En lugar de cerrar el proceso (lo que apagaría las alarmas horarias), cancelamos el cierre ('e.Cancel = true')
    /// y ocultamos la ventana en la bandeja del sistema para que siga funcionando en segundo plano.
    /// </summary>
    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!_isExplicitExit && _trayIcon != null)
        {
            e.Cancel = true; // Impide que el programa muera
            StopAllOnboardingVideos();
            DialogVideoPlayer.Stop();
            Hide(); // Esconde la ventana de la barra de tareas dejándola viva junto al reloj
            return;
        }

        // Si el usuario eligió "Salir completamente", detenemos el reloj, cualquier aviso activo y limpiamos el icono
        _desktopToastSequenceId++;
        _activeDesktopToast?.CancelAndClose();
        _activeDesktopToast = null;
        _alarmScheduler.CancelAlarms();
        DisposeTrayIcon();
    }

    /// <summary>
    /// Lanza manualmente la secuencia de avisos con vídeo (usado para pruebas con el argumento --test-toast).
    /// </summary>
    public void TriggerTestNotification()
    {
        ShowDesktopNotification("¡Hora de moverse!");
    }

    /// <summary>
    /// Dispara en pantalla la secuencia de 5 tarjetas flotantes ('NotificationToastWindow'),
    /// mostrando cada vídeo de ejercicio durante 20 segundos antes de ocultarse y pasar al siguiente.
    /// </summary>
    private void ShowDesktopNotification(string title)
    {
        Dispatcher.Invoke(() =>
        {
            _desktopToastSequenceId++;
            int sequenceId = _desktopToastSequenceId;
            _activeDesktopToast?.CancelAndClose();

            ShowNextExerciseToast(title, exerciseIndex: 0, sequenceId: sequenceId);
        });
    }

    private void ShowNextExerciseToast(string title, int exerciseIndex, int sequenceId)
    {
        if (sequenceId != _desktopToastSequenceId || exerciseIndex >= _exercises.Count)
        {
            if (sequenceId == _desktopToastSequenceId)
            {
                _activeDesktopToast = null;
            }
            return;
        }

        var (_, shortTitle, videoFile) = _exercises[exerciseIndex];
        var toastWindow = new NotificationToastWindow(
            title,
            onClickAction: () => RestoreWindowFromTray(),
            exerciseSubtitle: shortTitle,
            videoFileName: videoFile,
            durationSeconds: 20,
            onClosedCallback: completedNaturally =>
            {
                if (sequenceId != _desktopToastSequenceId) return;

                if (completedNaturally)
                {
                    ShowNextExerciseToast(title, exerciseIndex + 1, sequenceId);
                }
                else
                {
                    _activeDesktopToast = null;
                }
            });

        _activeDesktopToast = toastWindow;
        toastWindow.Show();
    }

    // ========================================================================
    // 2. CARGA DE DATOS EN PANTALLA Y CAMBIO DE TEMA (MODO CLARO / OSCURO)
    // ========================================================================
    /// <summary>
    /// Lee todos los valores guardados en 'UserPreferences' y actualiza los textos e interruptores de la ventana.
    /// </summary>
    private void LoadUserPreferencesIntoUi()
    {
        StartTimeText.Text = _userPreferences.GetStartTime();
        EndTimeText.Text = _userPreferences.GetEndTime();

        SoundSwitch.IsChecked = _userPreferences.IsSoundEnabled();
        StartWithSystemSwitch.IsChecked = _userPreferences.IsStartWithSystemEnabled();
        DarkModeSwitch.IsChecked = _userPreferences.IsDarkModeEnabled();

        // Sincroniza el Registro de arranque automático de Windows con el valor actual
        _userPreferences.SyncWindowsStartupRegistry(_userPreferences.IsStartWithSystemEnabled());

        // Si anteriormente había quedado guardado "Silent", lo restablecemos a "Predeterminado"
        if (_userPreferences.GetNotificationSoundUri() == "Silent")
        {
            _userPreferences.SetNotificationSound("Asterisk", "Predeterminado");
        }

        SelectedSoundTitleText.Text = $"🎵 {_userPreferences.GetNotificationSoundTitle()}";

        ApplyTheme(_userPreferences.IsDarkModeEnabled());
    }

    /// <summary>
    /// Cambia instantáneamente los colores de fondo, tarjetas y textos entre Modo Claro y Modo Oscuro.
    /// Usa exactamente los mismos códigos hexadecimales que HomeScreen.kt en Android.
    /// </summary>
    private void ApplyTheme(bool isDarkMode)
    {
        var screenBg = isDarkMode ? DarkScreenBgBrush : LightScreenBgBrush;
        var cardBg = isDarkMode ? DarkCardBgBrush : LightCardBgBrush;
        var timeBoxBg = isDarkMode ? DarkTimeBoxBgBrush : LightTimeBoxBgBrush;
        var textBrush = isDarkMode ? DarkTextBrush : LightTextBrush;

        // Fondo general de la ventana
        Background = screenBg;
        RootGrid.Background = screenBg;

        // Fondo de las 3 tarjetas principales y del menú de Ajustes
        IntervalCard.Background = cardBg;
        NotificationsCard.Background = cardBg;
        ExercisesCard.Background = cardBg;
        SettingsCardBorder.Background = cardBg;

        // Cajas clicables de hora Inicio / Final
        StartTimeBox.Background = timeBoxBg;
        EndTimeBox.Background = timeBoxBg;

        // Botones del menú de Ajustes
        ShareActionBtn.Background = timeBoxBg;
        ContactActionBtn.Background = timeBoxBg;
        AboutActionBtn.Background = timeBoxBg;
        SupportActionBtn.Background = timeBoxBg;

        // Textos e iconos adaptativos (negros en modo claro, blancos en modo oscuro)
        HamburgerIconText.Foreground = textBrush;
        StartLabelText.Foreground = textBrush;
        EndLabelText.Foreground = textBrush;
        StartTimeText.Foreground = textBrush;
        EndTimeText.Foreground = textBrush;
        StartClockIcon.Foreground = textBrush;
        EndClockIcon.Foreground = textBrush;

        SoundLabelText.Foreground = textBrush;
        StartWithSystemLabelText.Foreground = textBrush;

        SettingsTitleText.Foreground = textBrush;
        SettingsCloseHamburgerText.Foreground = textBrush;
        DarkModeLabelText.Foreground = textBrush;
        ShareActionText.Foreground = textBrush;
        ContactActionText.Foreground = textBrush;
        AboutActionText.Foreground = textBrush;
        SupportActionText.Foreground = textBrush;

        // Textos de los 5 ejercicios
        foreach (var exerciseText in _exerciseRowTexts)
        {
            exerciseText.Foreground = textBrush;
        }

        // Mensaje Toast inferior (oscuro en modo claro; invertido a blanco con texto negro en modo oscuro)
        InAppToastBorder.Background = isDarkMode ? DarkToastBgBrush : LightToastBgBrush;
        InAppToastText.Foreground = isDarkMode ? LightTextBrush : DarkTextBrush;
    }

    // ========================================================================
    // 3. FLUJO DE ONBOARDING (LAS 5 PANTALLAS DE BIENVENIDA)
    // ========================================================================
    private void ShowOnboardingScreen()
    {
        _currentOnboardingIndex = 0;
        HomeScrollViewer.Visibility = Visibility.Collapsed;
        OnboardingOverlay.Visibility = Visibility.Visible;
        RenderOnboardingPage(animate: false);
    }

    private void ShowHomeScreen()
    {
        StopAllOnboardingVideos();
        OnboardingOverlay.Visibility = Visibility.Collapsed;
        HomeScrollViewer.Visibility = Visibility.Visible;
    }

    /// <summary>
    /// Dibuja en pantalla la página actual del Onboarding (0, 1, 2, 3 o 4).
    /// </summary>
    private void RenderOnboardingPage(bool animate)
    {
        var page = _onboardingPages[_currentOnboardingIndex];

        if (page.IsExercisePage)
        {
            // Pantalla 3: Mostramos el carrusel horizontal con los 5 vídeos de ejercicios
            OnboardingStandardPanel.Visibility = Visibility.Collapsed;
            OnboardingExercisesPanel.Visibility = Visibility.Visible;
            StartAllOnboardingVideos();
        }
        else
        {
            // Pantallas 1, 2, 4 y 5: Pausamos los vídeos del carrusel y mostramos Título/Icono + Descripción
            StopAllOnboardingVideos();
            OnboardingExercisesPanel.Visibility = Visibility.Collapsed;
            OnboardingStandardPanel.Visibility = Visibility.Visible;

            if (page.Title != null)
            {
                // Pantalla 1: Muestra "¡Hola!" en grande
                OnboardingTitleText.Text = page.Title;
                OnboardingTitleText.Visibility = Visibility.Visible;
                OnboardingIconText.Visibility = Visibility.Collapsed;
            }
            else
            {
                // Pantallas 2, 4 y 5: Muestra el icono verde correspondiente (♥, ⚡ o ⏰)
                OnboardingTitleText.Visibility = Visibility.Collapsed;
                OnboardingIconText.Text = page.IconSymbol ?? "♥";
                OnboardingIconText.Visibility = Visibility.Visible;
            }

            OnboardingDescText.Text = page.Description;
        }

        // En las páginas 1 a 4 mostramos el botón redondo con flecha (➔); en la 5ª mostramos "¡Vamos!"
        OnboardingNextArrowBtn.Visibility = page.IsLastPage ? Visibility.Collapsed : Visibility.Visible;
        OnboardingFinishBtn.Visibility = page.IsLastPage ? Visibility.Visible : Visibility.Collapsed;

        // Animación suave de aparición (fadeIn de 320ms) al pasar de página
        if (animate)
        {
            var fade = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(320));
            OnboardingContentContainer.BeginAnimation(OpacityProperty, fade);
        }
    }

    /// <summary>
    /// Avanza a la siguiente página del Onboarding al pulsar el botón circular de la flecha (➔).
    /// </summary>
    private void OnOnboardingNextClick(object sender, MouseButtonEventArgs e)
    {
        if (_currentOnboardingIndex < _onboardingPages.Count - 1)
        {
            _currentOnboardingIndex++;
            RenderOnboardingPage(animate: true);
        }
    }

    /// <summary>
    /// Al pulsar "¡Vamos!" en la 5ª pantalla, guarda en disco que el Onboarding ya se completó,
    /// pasa a la pantalla HOME y activa las alarmas horarias (idéntico a MainActivity.kt líneas 82-86).
    /// </summary>
    private void OnOnboardingFinishClick(object sender, MouseButtonEventArgs e)
    {
        _userPreferences.SetOnboardingCompleted(true);
        ShowHomeScreen();
        _alarmScheduler.ScheduleHourlyAlarms();
    }

    /// <summary>
    /// Construye las 5 tarjetas de vídeo del carrusel horizontal de la Pantalla 3 del Onboarding.
    /// </summary>
    private void BuildOnboardingCarousel()
    {
        OnboardingCarouselStack.Children.Clear();
        _onboardingVideoPlayers.Clear();

        foreach (var (_, shortTitle, videoFile) in _exercises)
        {
            var itemPanel = new StackPanel
            {
                Width = 260,
                Margin = new Thickness(6, 0, 6, 0)
            };

            var titleBlock = new TextBlock
            {
                Text = shortTitle,
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.Black,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 8)
            };

            var videoBorder = new Border
            {
                Height = 160,
                CornerRadius = new CornerRadius(12),
                Background = Brushes.White,
                BorderBrush = CreateBrush("#E6F4F1"),
                BorderThickness = new Thickness(1),
                ClipToBounds = true
            };

            // MediaElement es el reproductor de vídeo nativo de Windows en WPF (equivalente a VideoView en Android).
            // Usamos Stretch.Uniform y centrado horizontal/vertical para que el vídeo 1920x1080 se vea entero sin recortarse.
            var mediaPlayer = new MediaElement
            {
                LoadedBehavior = MediaState.Manual,
                UnloadedBehavior = MediaState.Stop,
                IsMuted = true, // Silencioso igual que en Android (mp.setVolume(0f, 0f))
                Stretch = Stretch.Uniform,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            string fullVideoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "Videos", videoFile);
            if (File.Exists(fullVideoPath))
            {
                mediaPlayer.Source = new Uri(fullVideoPath, UriKind.Absolute);
            }

            // Cuando el vídeo llega al final, vuelve al inicio y se reproduce en bucle infinito (isLooping = true)
            mediaPlayer.MediaEnded += (s, _) =>
            {
                if (s is MediaElement me)
                {
                    me.Position = TimeSpan.FromMilliseconds(1);
                    me.Play();
                }
            };

            videoBorder.Child = mediaPlayer;
            itemPanel.Children.Add(titleBlock);
            itemPanel.Children.Add(videoBorder);

            OnboardingCarouselStack.Children.Add(itemPanel);
            _onboardingVideoPlayers.Add(mediaPlayer);
        }
    }

    private void StartAllOnboardingVideos()
    {
        foreach (var player in _onboardingVideoPlayers)
        {
            try
            {
                player.Position = TimeSpan.Zero;
                player.Play();
            }
            catch { }
        }
    }

    private void StopAllOnboardingVideos()
    {
        foreach (var player in _onboardingVideoPlayers)
        {
            try
            {
                player.Stop();
            }
            catch { }
        }
    }

    // ========================================================================
    // 5. SECCIÓN EJERCICIOS Y DIÁLOGO REPRODUCTOR DE VÍDEO (ExerciseVideoDialog)
    // ========================================================================
    /// <summary>
    /// Crea las 5 filas de la tarjeta "Ejercicios", cada una con su botón verde de reproducción (▶).
    /// </summary>
    private void BuildExercisesList()
    {
        ExercisesListPanel.Children.Clear();
        _exerciseRowTexts.Clear();

        foreach (var (exerciseName, _, videoFile) in _exercises)
        {
            var rowGrid = new Grid
            {
                Margin = new Thickness(0, 8, 0, 8)
            };
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var nameText = new TextBlock
            {
                Text = exerciseName,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = LightTextBrush,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(nameText, 0);

            // Botón circular verde esmeralda con icono blanco de Play (▶)
            var playBtnBorder = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(14),
                Background = EmeraldBrush,
                Cursor = System.Windows.Input.Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(12, 0, 0, 0),
                ToolTip = $"Ver vídeo de {exerciseName}"
            };

            var playIcon = new TextBlock
            {
                Text = "▶",
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 0, 0)
            };
            playBtnBorder.Child = playIcon;

            string capturedName = exerciseName;
            string capturedVideo = videoFile;
            playBtnBorder.MouseLeftButtonUp += (_, _) => OpenExerciseVideoDialog(capturedName, capturedVideo);

            Grid.SetColumn(playBtnBorder, 1);

            rowGrid.Children.Add(nameText);
            rowGrid.Children.Add(playBtnBorder);

            _exerciseRowTexts.Add(nameText);
            ExercisesListPanel.Children.Add(rowGrid);
        }
    }

    /// <summary>
    /// Abre la ventana emergente modal con la demostración en vídeo MP4 del ejercicio pulsado.
    /// </summary>
    private void OpenExerciseVideoDialog(string exerciseName, string videoFile)
    {
        VideoDialogTitleText.Text = exerciseName;
        ExerciseVideoOverlay.Visibility = Visibility.Visible;

        string fullPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "Videos", videoFile);
        if (File.Exists(fullPath))
        {
            DialogVideoPlayer.Source = new Uri(fullPath, UriKind.Absolute);
            DialogVideoPlayer.Position = TimeSpan.Zero;
            DialogVideoPlayer.Play();
        }
    }

    /// <summary>
    /// Cuando el vídeo del diálogo termina, lo rebobina al inicio automáticamente para que sea un bucle continuo sin parpadeos.
    /// </summary>
    private void OnDialogVideoEnded(object sender, RoutedEventArgs e)
    {
        DialogVideoPlayer.Position = TimeSpan.FromMilliseconds(1);
        DialogVideoPlayer.Play();
    }

    private void OnCloseExerciseVideoClick(object sender, MouseButtonEventArgs e)
    {
        DialogVideoPlayer.Stop();
        ExerciseVideoOverlay.Visibility = Visibility.Collapsed;
    }

    // ========================================================================
    // 6. RULETA VERTICAL DE HORA 24H (WheelTimePickerDialog)
    // ========================================================================
    private void OnStartTimeBoxClick(object sender, MouseButtonEventArgs e)
    {
        _isEditingStartTime = true;
        OpenTimePickerWithTime(_userPreferences.GetStartTime());
    }

    private void OnEndTimeBoxClick(object sender, MouseButtonEventArgs e)
    {
        _isEditingStartTime = false;
        OpenTimePickerWithTime(_userPreferences.GetEndTime());
    }

    /// <summary>
    /// Abre el diálogo de ruleta 24h posicionado en la hora y minuto actuales.
    /// </summary>
    private void OpenTimePickerWithTime(string currentTime)
    {
        string[] parts = currentTime.Split(':');
        _wheelHour = parts.Length > 0 && int.TryParse(parts[0], out int h) ? Math.Clamp(h, 0, 23) : 8;
        _wheelMinute = parts.Length > 1 && int.TryParse(parts[1], out int m) ? Math.Clamp(m, 0, 59) : 0;

        UpdateWheelPickerLabels();
        TimePickerOverlay.Visibility = Visibility.Visible;
    }

    /// <summary>
    /// Actualiza los 3 números visibles de cada columna de la ruleta (anterior, seleccionado en el centro y siguiente).
    /// </summary>
    private void UpdateWheelPickerLabels()
    {
        int prevHour = (_wheelHour + 23) % 24;
        int nextHour = (_wheelHour + 1) % 24;
        HourPrevText.Text = $"{prevHour:D2}";
        HourSelectedText.Text = $"{_wheelHour:D2}";
        HourNextText.Text = $"{nextHour:D2}";

        int prevMin = (_wheelMinute + 59) % 60;
        int nextMin = (_wheelMinute + 1) % 60;
        MinutePrevText.Text = $"{prevMin:D2}";
        MinuteSelectedText.Text = $"{_wheelMinute:D2}";
        MinuteNextText.Text = $"{nextMin:D2}";
    }

    // Permite girar las ruletas de hora y minuto con la rueda del ratón
    private void OnHourWheelScroll(object sender, MouseWheelEventArgs e)
    {
        _wheelHour = e.Delta > 0 ? (_wheelHour + 23) % 24 : (_wheelHour + 1) % 24;
        UpdateWheelPickerLabels();
    }

    private void OnMinuteWheelScroll(object sender, MouseWheelEventArgs e)
    {
        _wheelMinute = e.Delta > 0 ? (_wheelMinute + 59) % 60 : (_wheelMinute + 1) % 60;
        UpdateWheelPickerLabels();
    }

    // También permite mover las ruletas haciendo clic en el número de arriba o de abajo
    private void OnPrevHourClick(object sender, MouseButtonEventArgs e)
    {
        _wheelHour = (_wheelHour + 23) % 24;
        UpdateWheelPickerLabels();
    }

    private void OnNextHourClick(object sender, MouseButtonEventArgs e)
    {
        _wheelHour = (_wheelHour + 1) % 24;
        UpdateWheelPickerLabels();
    }

    private void OnPrevMinuteClick(object sender, MouseButtonEventArgs e)
    {
        _wheelMinute = (_wheelMinute + 59) % 60;
        UpdateWheelPickerLabels();
    }

    private void OnNextMinuteClick(object sender, MouseButtonEventArgs e)
    {
        _wheelMinute = (_wheelMinute + 1) % 60;
        UpdateWheelPickerLabels();
    }

    private void OnCancelTimePickerClick(object sender, MouseButtonEventArgs e)
    {
        TimePickerOverlay.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// Al pulsar "OK" en la ruleta, guarda la hora formateada ("HH:mm") en disco y actualiza las alarmas.
    /// </summary>
    private void OnConfirmTimePickerClick(object sender, MouseButtonEventArgs e)
    {
        string formatted = $"{_wheelHour:D2}:{_wheelMinute:D2}";
        if (_isEditingStartTime)
        {
            StartTimeText.Text = formatted;
            _userPreferences.SetStartTime(formatted);
        }
        else
        {
            EndTimeText.Text = formatted;
            _userPreferences.SetEndTime(formatted);
        }

        _alarmScheduler.ScheduleHourlyAlarms();
        TimePickerOverlay.Visibility = Visibility.Collapsed;
    }

    // ========================================================================
    // 7. INTERRUPTORES DE NOTIFICACIONES Y SELECTOR DE TONO
    // ========================================================================
    private void OnSoundSwitchChanged(object? sender, bool isChecked)
    {
        _userPreferences.SetSoundEnabled(isChecked);
        if (isChecked)
        {
            AlarmScheduler.PlaySelectedSound(_userPreferences.GetNotificationSoundUri());
        }
    }

    /// <summary>
    /// Activa o desactiva el arranque automático de 5anHour al iniciar Windows en el Registro del sistema.
    /// </summary>
    private void OnStartWithSystemSwitchChanged(object? sender, bool isChecked)
    {
        _userPreferences.SetStartWithSystemEnabled(isChecked);
        ShowInAppToast(
            isChecked
                ? "5anHour se iniciará automáticamente al encender el equipo."
                : "Se ha desactivado el inicio automático con Windows."
        );
    }

    /// <summary>
    /// Crea la lista de tonos de notificación seleccionables al pulsar sobre "🎵 Predeterminado".
    /// </summary>
    private void BuildSoundOptionsList()
    {
        SoundOptionsPanel.Children.Clear();

        foreach (var (key, title) in _soundOptions)
        {
            var optionBorder = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderBrush = EmeraldBrush,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 8),
                Cursor = System.Windows.Input.Cursors.Hand,
                Background = Brushes.White
            };

            var optionText = new TextBlock
            {
                Text = $"🎵  {title}",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.Black
            };

            optionBorder.Child = optionText;

            string capturedKey = key;
            string capturedTitle = title;
            optionBorder.MouseLeftButtonUp += (_, _) =>
            {
                _userPreferences.SetNotificationSound(capturedKey, capturedTitle);
                SelectedSoundTitleText.Text = $"🎵 {capturedTitle}";
                AlarmScheduler.PlaySelectedSound(capturedKey); // Reproduce una muestra al elegirlo
            };

            SoundOptionsPanel.Children.Add(optionBorder);
        }
    }

    private void OnOpenSoundPickerClick(object sender, MouseButtonEventArgs e)
    {
        SoundPickerOverlay.Visibility = Visibility.Visible;
    }

    private void OnCloseSoundPickerClick(object sender, MouseButtonEventArgs e)
    {
        SoundPickerOverlay.Visibility = Visibility.Collapsed;
    }

    // ========================================================================
    // 8. MENÚ DE AJUSTES (☰), MODO OSCURO, COMPARTIR, CONTACTO Y ACERCA DE
    // ========================================================================
    private void OnOpenSettingsMenuClick(object sender, MouseButtonEventArgs e)
    {
        SettingsOverlay.Visibility = Visibility.Visible;
    }

    private void OnCloseSettingsMenuClick(object sender, MouseButtonEventArgs e)
    {
        SettingsOverlay.Visibility = Visibility.Collapsed;
    }

    private void OnDarkModeSwitchChanged(object? sender, bool isChecked)
    {
        _userPreferences.SetDarkModeEnabled(isChecked);
        ApplyTheme(isChecked);
    }

    /// <summary>
    /// Acción del botón "Compartir": copia el texto oficial al portapapeles de Windows para pegarlo en WhatsApp, Telegram o correo.
    /// </summary>
    private void OnShareActionClick(object sender, MouseButtonEventArgs e)
    {
        const string shareText = "¡Te recomiendo 5anHour! Una app genial que te avisa para moverte cada hora y cuidar tu salud. Descárgala en www.5anHour.com";
        try
        {
            System.Windows.Clipboard.SetText(shareText);
            ShowInAppToast("¡Recomendación copiada al portapapeles para compartir!");
        }
        catch
        {
            ShowInAppToast(shareText);
        }
        SettingsOverlay.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// Acción del botón "Contacto": copia directamente la dirección oficial 'luciagarciarz@protonmail.com'
    /// al portapapeles de Windows y muestra un aviso Toast en pantalla (igual que Compartir),
    /// para que funcione tanto si el usuario usa correo en el navegador (Gmail/Outlook Web) como cliente de PC.
    /// </summary>
    private void OnContactActionClick(object sender, MouseButtonEventArgs e)
    {
        const string contactEmail = "luciagarciarz@protonmail.com";
        try
        {
            System.Windows.Clipboard.SetText(contactEmail);
            ShowInAppToast($"Dirección copiada al portapapeles: {contactEmail}");
        }
        catch
        {
            ShowInAppToast($"Escríbenos a: {contactEmail}");
        }
        SettingsOverlay.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// Acción del botón "Acerca de": cierra el menú de Ajustes y despliega la pantalla completa 'AboutScreenOverlay'.
    /// </summary>
    private void OnAboutActionClick(object sender, MouseButtonEventArgs e)
    {
        SettingsOverlay.Visibility = Visibility.Collapsed;
        AboutScreenOverlay.Visibility = Visibility.Visible;
    }

    private void OnCloseAboutScreenClick(object sender, MouseButtonEventArgs e)
    {
        AboutScreenOverlay.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// Acción del botón "Ayúdanos a mejorar": cierra el menú de Ajustes y despliega
    /// el diálogo modal con las dos opciones oficiales (PayPal Donate y Buy me a coffee) con animación Pop-in.
    /// </summary>
    private void OnSupportActionClick(object sender, MouseButtonEventArgs e)
    {
        SettingsOverlay.Visibility = Visibility.Collapsed;
        ShowSupportOverlayAnimated(withStartupDelay: false);
    }

    /// <summary>
    /// Muestra la ventana modal "Ayúdanos a mejorar" con un efecto de aparición "Pop-in" suave
    /// (Zoom desde el 86% al 100% + fundido de opacidad). Si se llama al arrancar la aplicación
    /// ('withStartupDelay = true'), espera 1.3 segundos desde que la ventana ya se ha dibujado
    /// en pantalla ('ContentRendered') para que primero se vea con calma la pantalla principal.
    /// </summary>
    private void ShowSupportOverlayAnimated(bool withStartupDelay)
    {
        void RunPopInAnimation()
        {
            SupportBackdropBorder.Opacity = 0;
            SupportCardBorder.Opacity = 0;
            SupportCardScale.ScaleX = 0.86;
            SupportCardScale.ScaleY = 0.86;
            SupportOverlay.Visibility = Visibility.Visible;

            var fadeOutEase = new CubicEase { EasingMode = EasingMode.EaseOut };
            var popOutEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.28 };

            var backdropFade = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(320))
            {
                EasingFunction = fadeOutEase
            };
            var cardFade = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(340))
            {
                EasingFunction = fadeOutEase
            };
            var scaleAnim = new DoubleAnimation(0.86, 1.0, TimeSpan.FromMilliseconds(420))
            {
                EasingFunction = popOutEase
            };

            SupportBackdropBorder.BeginAnimation(OpacityProperty, backdropFade);
            SupportCardBorder.BeginAnimation(OpacityProperty, cardFade);
            SupportCardScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, scaleAnim);
            SupportCardScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, scaleAnim);
        }

        if (withStartupDelay)
        {
            void StartDelayAfterRender(object? s, EventArgs e)
            {
                ContentRendered -= StartDelayAfterRender;
                var delayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1300) };
                delayTimer.Tick += (_, _) =>
                {
                    delayTimer.Stop();
                    RunPopInAnimation();
                };
                delayTimer.Start();
            }

            ContentRendered += StartDelayAfterRender;
        }
        else
        {
            RunPopInAnimation();
        }
    }

    private void OnCloseSupportOverlayClick(object sender, MouseButtonEventArgs e)
    {
        SupportOverlay.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// Abre la pasarela oficial de donación de PayPal en el navegador predeterminado.
    /// </summary>
    private void OnPaypalDonateClick(object sender, MouseButtonEventArgs e)
    {
        SupportOverlay.Visibility = Visibility.Collapsed;
        OpenExternalUrl("https://www.paypal.com/donate/?hosted_button_id=8UPCWCDS9V7XQ");
    }

    /// <summary>
    /// Abre la página oficial de Buy me a coffee en el navegador predeterminado.
    /// </summary>
    private void OnBuyMeACoffeeClick(object sender, MouseButtonEventArgs e)
    {
        SupportOverlay.Visibility = Visibility.Collapsed;
        OpenExternalUrl("https://buymeacoffee.com/luciagarciarz");
    }

    // ========================================================================
    // 9. UTILIDADES AUXILIARES
    // ========================================================================
    /// <summary>
    /// Muestra un mensaje flotante en la parte inferior de la ventana durante 3 segundos (equivalente a Toast.makeText en Android).
    /// </summary>
    private void ShowInAppToast(string message)
    {
        InAppToastText.Text = message;
        InAppToastBorder.Visibility = Visibility.Visible;
        _inAppToastTimer.Stop();
        _inAppToastTimer.Start();
    }

    /// <summary>
    /// Abre una dirección web (https://) o de correo (mailto:) en el programa predeterminado de Windows.
    /// </summary>
    private static void OpenExternalUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch { }
    }

    /// <summary>
    /// Convierte un código hexadecimal (ej. "#0CBC8C") en una brocha de pintura ('SolidColorBrush') optimizada para WPF.
    /// </summary>
    private static SolidColorBrush CreateBrush(string hex)
    {
        var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze(); // 'Freeze()' bloquea la brocha en memoria para que rinda al máximo sin gastar RAM extra
        return brush;
    }
}
