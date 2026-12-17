using UnityEngine;

public class GlobalTimeManager : MonoBehaviour
{
    public static GlobalTimeManager Instance { get; private set; }

    [Header("Configuración de Tiempo")]
    [Tooltip("Duración aproximada en minutos reales de cada fase lunar (una noche completa de 21:00 a 06:00 = 7 minutos)")]
    public float duracionFaseLunarMinutos = 7f;

    [Tooltip("Segundos reales que dura una hora de juego (~46.67s para que 9 horas nocturnas duren 7 minutos)")]
    public float realSecondsPerHour = 46.66667f;

    [Tooltip("Si está activo, al llegar a las 06:00 AM avanza a la siguiente fase lunar y reinicia la noche a las 21:00")]
    public bool reiniciarNocheAlTerminar = true;

    [Header("Current Status")]
    [Range(0f, 24f)] public float currentHour = 21f; // Empieza a las 21:00 de la noche

    [HideInInspector] public bool isTimePaused = false; // Nueva variable para congelar el tiempo (ej. en el tutorial)

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            RecalcularSegundosPorHora();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnValidate()
    {
        RecalcularSegundosPorHora();
    }

    /// <summary>
    /// Ajusta cuántos segundos reales dura cada hora del juego para que las 9 horas nocturnas (21:00 a 06:00)
    /// duren los minutos configurados (por defecto 7 minutos = 420 segundos).
    /// </summary>
    public void RecalcularSegundosPorHora()
    {
        if (duracionFaseLunarMinutos > 0.05f)
        {
            realSecondsPerHour = (duracionFaseLunarMinutos * 60f) / 9f;
        }
    }

    void Update()
    {
        // Tiempo pausado en Tutorial
        if (isTimePaused) return;

        float segundosPorHora = Mathf.Max(0.1f, realSecondsPerHour);

        // Calcula cuántas horas de juego avanzan por cada segundo real transcurrido
        float hoursPerRealSecond = 1f / segundosPorHora;

        // Avanza la hora del juego usando DeltaTime
        currentHour += Time.deltaTime * hoursPerRealSecond;

        // Corrección del ciclo de 24 horas estándar
        if (currentHour >= 24f)
        {
            currentHour -= 24f;
        }

        // CONTROL DE FIN DE LA NOCHE: Si llega o pasa de las 6:00 AM (pero viene desde la noche)
        // Usamos un pequeño margen (ej. entre 6:00 y 7:00) para evitar que se active erróneamente al inicializar
        if (currentHour >= 6f && currentHour < 7f)
        {
            if (reiniciarNocheAlTerminar)
            {
                currentHour = 21f;
            }
            else
            {
                currentHour = 6f;
                isTimePaused = true;
            }

            // Si SistemaFasesLunares está activo avanzando automáticamente en Talca Actual, él controla el cambio tras las 3 campanadas
            bool controladoPorFasesLunares = SistemaFasesLunares.InstanciaActiva != null &&
                                             SistemaFasesLunares.InstanciaActiva.enabled &&
                                             SistemaFasesLunares.InstanciaActiva.avanzarAutomaticamente;

            if (!controladoPorFasesLunares && GameManager.Instance != null)
            {
                GameManager.Instance.AdvanceMoonPhase();
            }
        }
    }
}

