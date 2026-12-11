// ============================================================================
// LÓGICA DEL AVISO EMERGENTE DE ESCRITORIO (Controls/NotificationToastWindow.xaml.cs)
// ============================================================================
// ¿QUÉ HACE ESTE ARCHIVO?
// 1. Coloca la tarjeta de aviso en la mitad derecha del monitor (centrada verticalmente
//    en el borde derecho de la pantalla).
// 2. Hace una animación deslizante ('slide-in') desde fuera del borde derecho hacia
//    adentro combinada con fundido de opacidad ('fadeIn').
// 3. Reproduce en bucle el vídeo del ejercicio asignado durante los segundos configurados
//    (20 segundos por defecto) y se retira deslizándose hacia la derecha automáticamente.
// 4. Si el usuario hace clic sobre el aviso, abre la ventana principal de 5anHour
//    (exactamente igual que el 'showPendingIntent' en Android). Si pulsa '✕', solo lo descarta.
// ============================================================================

using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace FiveAnHourWindows.Controls;

public partial class NotificationToastWindow : Window
{
    // Acción opcional que se ejecuta al hacer clic en el aviso (abre la ventana de 5anHour)
    private readonly Action? _onClickAction;

    // Callback que avisa al finalizar: true si se cerró solo al agotar el tiempo; false si lo cerró el usuario
    private readonly Action<bool>? _onClosedCallback;

    // Temporizador que cierra el aviso automáticamente pasados los segundos indicados
    private readonly DispatcherTimer _autoCloseTimer;

    private bool _isClosing;

    public NotificationToastWindow(
        string title,
        Action? onClickAction = null,
        string? exerciseSubtitle = null,
        string? videoFileName = null,
        int durationSeconds = 20,
        Action<bool>? onClosedCallback = null)
    {
        InitializeComponent();
        _onClickAction = onClickAction;
        _onClosedCallback = onClosedCallback;

        // Ponemos el título (ej. "¡Hora de moverse!")
        ToastTitleText.Text = title;

        // Si se pasa un ejercicio y su archivo de vídeo, los mostramos y preparamos el bucle
        if (!string.IsNullOrWhiteSpace(exerciseSubtitle))
        {
            ExerciseSubtitleText.Text = exerciseSubtitle;
            ExerciseSubtitleText.Visibility = Visibility.Visible;
        }

        if (!string.IsNullOrWhiteSpace(videoFileName))
        {
            string fullVideoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "Videos", videoFileName);
            if (File.Exists(fullVideoPath))
            {
                VideoContainerBorder.Visibility = Visibility.Visible;
                ExerciseVideoPlayer.Source = new Uri(fullVideoPath, UriKind.Absolute);
                ExerciseVideoPlayer.MediaEnded += (_, _) =>
                {
                    if (!_isClosing)
                    {
                        ExerciseVideoPlayer.Position = TimeSpan.FromMilliseconds(1);
                        ExerciseVideoPlayer.Play();
                    }
                };
            }
            else
            {
                Height = 92;
            }
        }
        else
        {
            Height = 92;
        }

        // 'Loaded' se ejecuta justo cuando la ventana está lista para mostrarse en el monitor
        Loaded += (_, _) =>
        {
            // 'SystemParameters.WorkArea' nos da el área útil de la pantalla de Windows.
            // Colocamos la tarjeta en la MITAD DERECHA de la pantalla (centrada en vertical)
            // y la deslizamos desde fuera del borde derecho (startLeft) hasta su posición final (targetLeft).
            Rect workArea = SystemParameters.WorkArea;
            double startLeft = workArea.Right + 20;
            double targetLeft = workArea.Right - Width - 16;

            Top = workArea.Top + ((workArea.Height - Height) / 2.0);
            Left = startLeft;
            Opacity = 0;

            var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };

            // Animación deslizante horizontal (de derecha hacia adentro en 380ms)
            var slideIn = new DoubleAnimation(startLeft, targetLeft, TimeSpan.FromMilliseconds(380))
            {
                EasingFunction = easeOut
            };

            // Animación de opacidad (de 0 a 1 en 300ms)
            var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300))
            {
                EasingFunction = easeOut
            };

            BeginAnimation(LeftProperty, slideIn);
            BeginAnimation(OpacityProperty, fadeIn);

            if (VideoContainerBorder.Visibility == Visibility.Visible)
            {
                ExerciseVideoPlayer.Play();
            }
        };

        // Configuramos el temporizador de auto-cierre (20s por defecto para cada vídeo de ejercicio)
        _autoCloseTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(durationSeconds)
        };
        _autoCloseTimer.Tick += (_, _) =>
        {
            _autoCloseTimer.Stop();
            SlideOutAndClose(completedNaturally: true);
        };
        _autoCloseTimer.Start();
    }

    /// <summary>
    /// Cancela el temporizador y cierra la tarjeta inmediatamente (usado al reiniciar secuencia o salir).
    /// </summary>
    public void CancelAndClose()
    {
        CloseNow(completedNaturally: false);
    }

    /// <summary>
    /// Desliza suavemente la tarjeta de vuelta hacia el borde derecho antes de cerrarla.
    /// </summary>
    private void SlideOutAndClose(bool completedNaturally)
    {
        if (_isClosing) return;
        _isClosing = true;

        ExerciseVideoPlayer.Stop();

        Rect workArea = SystemParameters.WorkArea;
        double exitLeft = workArea.Right + 20;
        var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };

        var slideOut = new DoubleAnimation(Left, exitLeft, TimeSpan.FromMilliseconds(260))
        {
            EasingFunction = easeIn
        };
        var fadeOut = new DoubleAnimation(Opacity, 0, TimeSpan.FromMilliseconds(240))
        {
            EasingFunction = easeIn
        };

        slideOut.Completed += (_, _) =>
        {
            Close();
            _onClosedCallback?.Invoke(completedNaturally);
        };

        BeginAnimation(LeftProperty, slideOut);
        BeginAnimation(OpacityProperty, fadeOut);
    }

    private void CloseNow(bool completedNaturally)
    {
        if (_isClosing) return;
        _isClosing = true;

        _autoCloseTimer.Stop();
        ExerciseVideoPlayer.Stop();
        Close();
        _onClosedCallback?.Invoke(completedNaturally);
    }

    /// <summary>
    /// Cuando el usuario pulsa la '✕', descartamos el aviso sin abrir la ventana principal.
    /// </summary>
    private void OnDismissClicked(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        CloseNow(completedNaturally: false);
    }

    /// <summary>
    /// Cuando el usuario pulsa sobre el aviso, abrimos 5anHour y cerramos la tarjeta flotante.
    /// </summary>
    private void OnToastClicked(object sender, MouseButtonEventArgs e)
    {
        _onClickAction?.Invoke();
        CloseNow(completedNaturally: false);
    }
}
