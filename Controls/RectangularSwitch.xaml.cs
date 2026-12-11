// ============================================================================
// LÓGICA Y ANIMACIÓN DEL INTERRUPTOR (Controls/RectangularSwitch.xaml.cs)
// ============================================================================
// ¿QUÉ HACE ESTE ARCHIVO?
// Es el cerebro detrás de 'RectangularSwitch.xaml'.
// Guarda si el interruptor está encendido ('true') o apagado ('false'), cambia
// los colores del fondo y del pomo, y ejecuta la animación de deslizamiento
// suave de 200 milisegundos (exactamente igual que 'animateDpAsState' en Android).
// ============================================================================

using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation; // Librería de WPF para animar movimientos ('DoubleAnimation')

namespace FiveAnHourWindows.Controls;

public partial class RectangularSwitch : System.Windows.Controls.UserControl
{
    // Color corporativo Verde Esmeralda (#0CBC8C) convertido a formato nativo de WPF
    private static readonly System.Windows.Media.Color EmeraldColor =
        (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#0CBC8C");

    // 'event EventHandler<bool>? CheckedChanged':
    // Es el equivalente exacto a 'onCheckedChange: (Boolean) -> Unit' en Jetpack Compose.
    // Permite que la pantalla HOME se entere al instante cuando el usuario pulsa el interruptor.
    public event EventHandler<bool>? CheckedChanged;

    // Variable interna que guarda si está encendido (true) o apagado (false)
    private bool _isChecked;

    /// <summary>
    /// Propiedad pública para leer o fijar el estado desde fuera (por ejemplo al cargar la app).
    /// </summary>
    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            _isChecked = value;
            // Al cargar el estado inicial de disco, lo colocamos en su sitio directamente sin animar
            UpdateVisualState(animate: false);
        }
    }

    public RectangularSwitch()
    {
        // 'InitializeComponent()' lee el archivo 'RectangularSwitch.xaml' y dibuja los bordes en memoria
        InitializeComponent();
        UpdateVisualState(animate: false);
    }

    /// <summary>
    /// Se ejecuta cuando el usuario hace clic izquierdo sobre el interruptor.
    /// Invierte el valor (!isChecked), anima el pomo y avisa a la pantalla principal.
    /// </summary>
    private void OnSwitchClicked(object sender, MouseButtonEventArgs e)
    {
        // Invertimos el estado: si estaba en true pasa a false, y viceversa
        _isChecked = !_isChecked;

        // Ejecutamos la animación visual de 200ms
        UpdateVisualState(animate: true);

        // Avisamos a quien esté escuchando (ej. OnSoundSwitchChanged en MainWindow)
        CheckedChanged?.Invoke(this, _isChecked);
    }

    /// <summary>
    /// Actualiza los colores y la posición horizontal (X) del tirador interior.
    /// </summary>
    private void UpdateVisualState(bool animate)
    {
        // Si está encendido (ON), el pomo viaja a X = 29 píxeles (derecha). Si está apagado (OFF), vuelve a X = 0 (izquierda).
        double targetX = _isChecked ? 29.0 : 0.0;

        // En posición ON: Fondo verde esmeralda y pomo blanco.
        // En posición OFF: Fondo blanco y pomo verde esmeralda (idéntico a HomeScreen.kt líneas 1034-1044).
        var trackColor = _isChecked ? EmeraldColor : Colors.White;
        var thumbColor = _isChecked ? Colors.White : EmeraldColor;

        TrackBorder.Background = new SolidColorBrush(trackColor);
        ThumbBorder.Background = new SolidColorBrush(thumbColor);

        if (animate)
        {
            // Creamos una animación suave de 200 milisegundos con frenado progresivo ('EaseOut')
            var slideAnimation = new DoubleAnimation
            {
                To = targetX,
                Duration = TimeSpan.FromMilliseconds(200),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };

            // Aplicamos la animación sobre la propiedad 'X' de nuestro TranslateTransform
            ThumbTranslate.BeginAnimation(TranslateTransform.XProperty, slideAnimation);
        }
        else
        {
            // Colocación instantánea (sin animación) cuando se abre la ventana por primera vez
            ThumbTranslate.BeginAnimation(TranslateTransform.XProperty, null);
            ThumbTranslate.X = targetX;
        }
    }
}
