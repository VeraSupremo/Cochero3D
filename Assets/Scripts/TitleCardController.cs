using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Controla el texto intermitente de la escena TitleCard y la transición a la siguiente escena
/// (por defecto "Talca Actual") al presionar la tecla Espacio.
/// </summary>
public class TitleCardController : MonoBehaviour
{
    [Header("Texto Intermitente")]
    [Tooltip("Texto TMP que parpadeará indicando al jugador presionar Espacio")]
    [SerializeField] private TMP_Text textoContinuar;

    [Tooltip("Texto a mostrar en pantalla")]
    [SerializeField] private string mensajeContinuar = "Presione Espacio para continuar";

    [Tooltip("Velocidad del parpadeo del texto")]
    [SerializeField] private float velocidadParpadeo = 4f;

    [Tooltip("Opacidad mínima durante el parpadeo")]
    [SerializeField, Range(0f, 1f)] private float alphaMinimo = 0.05f;

    [Tooltip("Opacidad máxima durante el parpadeo")]
    [SerializeField, Range(0f, 1f)] private float alphaMaximo = 1f;

    [Header("Transición de Escena")]
#if UNITY_EDITOR
    [Tooltip("Arrastra aquí la escena a cargar al presionar Espacio")]
    [SerializeField] private SceneAsset escenaSiguienteAsset;
#endif
    [Tooltip("Nombre de la escena a cargar al presionar Espacio")]
    [SerializeField] private string nombreEscenaSiguiente = "Talca Actual";

    [Tooltip("Pequeño retardo inicial para evitar saltos accidentales al entrar a la escena")]
    [SerializeField] private float retardoInicialInput = 0.25f;

    private float tiempoEnEscena = 0f;
    private bool cargandoEscena = false;

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (escenaSiguienteAsset != null)
        {
            nombreEscenaSiguiente = escenaSiguienteAsset.name;
        }
    }
#endif

    private void Awake()
    {
        if (textoContinuar == null)
        {
            textoContinuar = GetComponent<TMP_Text>();
        }

        if (textoContinuar != null && !string.IsNullOrEmpty(mensajeContinuar))
        {
            textoContinuar.text = mensajeContinuar;
        }
    }

    private void Update()
    {
        tiempoEnEscena += Time.unscaledDeltaTime;

        if (textoContinuar != null)
        {
            float factor = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * velocidadParpadeo);
            textoContinuar.alpha = Mathf.Lerp(alphaMinimo, alphaMaximo, factor);
        }

        if (cargandoEscena || tiempoEnEscena < retardoInicialInput)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.juegoPausadoPorEscape)
        {
            return;
        }

        if (SePresionoEspacio())
        {
            CargarSiguienteEscena();
        }
    }

    private void CargarSiguienteEscena()
    {
        if (string.IsNullOrEmpty(nombreEscenaSiguiente))
        {
            Debug.LogWarning("[TitleCardController] No se configuró el nombre de la siguiente escena.");
            return;
        }

        cargandoEscena = true;

        if (RadioGame.Instance != null)
        {
            RadioGame.Instance.ReproducirSonidoClickUI();
        }

        Time.timeScale = 1f;
        if (GameManager.Instance != null)
        {
            GameManager.Instance.juegoDetenidoPorDialogo = false;
            GameManager.Instance.juegoPausadoPorEscape = false;
        }

        Debug.Log($"[TitleCardController] Cargando escena '{nombreEscenaSiguiente}'...");
        SceneManager.LoadScene(nombreEscenaSiguiente);
    }

    private bool SePresionoEspacio()
    {
        bool presionado = false;

        try
        {
            if (Input.GetKeyDown(KeyCode.Space))
            {
                presionado = true;
            }
        }
        catch { }

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            presionado = true;
        }
#endif

        return presionado;
    }
}
