using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Sistema de Fases Lunares exclusivo para la escena "Talca Actual".
/// Controla el ciclo continuo de 4 fases (aprox. 7 minutos cada una):
///   1) Luna Nueva (MoonPhase.New): oscurece el escenario con niebla negra densa, foco cercano en la carroza
///      y reducción del campo de visión en pantalla dejando ver solo la carroza y un pequeño radio alrededor.
///   2) Cuarto Creciente (MoonPhase.Waxing): luz plateada nocturna y visibilidad normal.
///   3) Luna Llena (MoonPhase.Full): aumenta la velocidad base del jugador y tiñe el ambiente amarillento/cálido.
///   4) Cuarto Menguante (MoonPhase.Third): luz azul tenue en transición hacia la siguiente Luna Nueva.
///
/// Al ir a cambiar de fase:
///   - Suena una campana 3 veces.
///   - Al completarse el cambio, devuelve al jugador al punto modificable "Origen".
///   - Si tenía una Misión Principal aceptada, la detiene para volver a aceptarla en la nueva fase.
///   - Si tenía una Misión Secundaria aceptada sin terminar, la da por terminada y asigna su puntaje.
/// </summary>
public class SistemaFasesLunares : MonoBehaviour
{
    // =========================================================================
    // CLASE CONFIGURABLE DE LUZ Y EFECTOS POR FASE EN EL INSPECTOR
    // =========================================================================

    [Serializable]
    public class ConfiguracionFaseLunar
    {
        [Tooltip("Nombre descriptivo de esta fase lunar")]
        public string nombreFase = "Fase Lunar";

        [Header("Luz del Escenario (Editable por Fase)")]
        [Tooltip("Color de la Directional Light del escenario durante esta fase")]
        public Color colorLuzEscenario = Color.white;

        [Tooltip("Intensidad de la Directional Light del escenario durante esta fase")]
        [Range(0f, 3f)] public float intensidadLuzEscenario = 1f;

        [Tooltip("Color de la iluminación ambiental global (RenderSettings.ambientLight)")]
        public Color colorLuzAmbiental = new Color(0.21f, 0.22f, 0.26f, 1f);

        [Tooltip("Color de tinte para el cielo (Skybox) si usa propiedad _Tint")]
        public Color colorTinteCielo = new Color(0.5f, 0.5f, 0.5f, 0.5f);

        [Tooltip("Tinte suave sobre toda la pantalla (ej. amarillento cálido en Luna Llena)")]
        public Color tinteAmbientePantalla = new Color(1f, 0.85f, 0.45f, 0f);

        [Header("Niebla 3D Atmosférica del Escenario")]
        [Tooltip("Activa niebla exponencial en el escenario 3D para oscurecer o teñir lo lejano")]
        public bool usarNieblaEscenario = true;

        [Tooltip("Color de la niebla lejana del escenario")]
        public Color colorNiebla = new Color(0.01f, 0.012f, 0.025f, 1f);

        [Tooltip("Densidad de la niebla (ej. 0.055 en Luna Nueva para que lo lejano se pierda en la oscuridad)")]
        [Range(0f, 0.15f)] public float densidadNiebla = 0.005f;

        [Header("Reducción de Campo de Visión / Foco en Carroza (Luna Nueva)")]
        [Tooltip("Si está activo, reduce el campo de visión alrededor de la carroza oscureciendo el resto")]
        public bool activarOscuridadCampoVision = false;

        [Tooltip("Radio de la zona iluminada alrededor de la carroza (en fracción del alto de pantalla)")]
        [Range(0.08f, 0.55f)] public float radioVisibleAlrededorCarroza = 0.22f;

        [Tooltip("Opacidad de la oscuridad/sombra fuera del campo de visión de la carroza")]
        [Range(0f, 1f)] public float opacidadOscuridadExterior = 0.985f;

        [Tooltip("Color de la sombra exterior (negro nocturno profundo)")]
        public Color colorOscuridadExterior = new Color(0.0f, 0.0f, 0.015f, 1f);

        [Header("Foco Cercano y Tintineo de Fuego (Fuegos Fatuos / Luna Nueva)")]
        [Tooltip("Color del foco de luz cercano alrededor de la carroza")]
        public Color colorFocoCarroza = new Color(0.0941f, 0.8039f, 0.7451f, 1f);

        [Tooltip("Intensidad del foco de luz cercano sobre la carroza durante Luna Nueva")]
        [Range(0f, 8f)] public float intensidadFocoCarroza = 0f;

        [Tooltip("Alcance en metros del foco de luz alrededor de la carroza")]
        [Range(5f, 40f)] public float rangoFocoCarroza = 18f;

        [Tooltip("Si está activo, la luz titila subiendo y bajando suavemente como llamas de fuegos fatuos")]
        public bool activarTintineoFuego = false;

        [Tooltip("Amplitud de variación del tintineo (ej. 0.45 = varía entre 55% y 145% de su intensidad)")]
        [Range(0f, 0.85f)] public float amplitudTintineo = 0.45f;

        [Tooltip("Velocidad del tintineo de fuego")]
        [Range(0.5f, 15f)] public float velocidadTintineo = 5.5f;

        [Header("Efecto / Beneficio en el Jugador")]
        [Tooltip("Multiplicador aplicado a la velocidad base de la carroza (1.0 = normal, 1.35 = +35% en Luna Llena)")]
        [Range(0.5f, 2.5f)] public float multiplicadorVelocidadBase = 1f;
    }

    // =========================================================================
    // 1. CONFIGURACION GENERAL, ORIGEN Y DURACION (7 MINUTOS)
    // =========================================================================

    [Header("1. Escena, Punto Origen y Duración")]
    [Tooltip("Nombre exacto de la escena donde únicamente debe funcionar este sistema")]
    public string nombreEscenaPermitida = "Talca Actual";

    [Tooltip("Punto modificable en el mapa ('Origen') donde inicia el jugador y al que vuelve tras cambiar de fase")]
    public Transform puntoOrigen;

    [Tooltip("Si está activo, el jugador parte siempre desde el punto 'Origen' al iniciar la escena")]
    public bool iniciarEnPuntoOrigen = true;

    [Tooltip("Si está activo, al completarse un cambio de fase devuelve al jugador al punto 'Origen'")]
    public bool volverAOrigenAlCambiarFase = true;

    [Tooltip("Duración aproximada en minutos reales de cada fase lunar (7 minutos por defecto = 420s)")]
    [Min(0.1f)] public float duracionFaseEnMinutos = 7f;

    [Tooltip("Si está activo, las 4 fases rotan automáticamente cada 7 minutos")]
    public bool avanzarAutomaticamente = true;

    [Tooltip("Si está activo, cada partida inicia en una fase lunar aleatoria y luego continúa en el orden cronológico")]
    public bool iniciarEnFaseAleatoria = true;

    [Tooltip("Fase lunar con la que inicia o transcurre la escena")]
    public MoonPhase faseActual = MoonPhase.New;

    [Header("2. Sonido de Campana al Cambiar de Fase (3 Campanadas)")]
    [Tooltip("Audio de campana (si lo dejas vacío, se genera automáticamente un sonido de campana metálica)")]
    public AudioClip sonidoCampanaCambioFase;

    [Tooltip("Cantidad de campanadas antes de completar el cambio de fase (3 por defecto)")]
    [Range(1, 6)] public int cantidadCampanadas = 3;

    [Tooltip("Segundos entre cada campanada")]
    [Range(0.2f, 2.5f)] public float intervaloEntreCampanadas = 0.85f;

    [Tooltip("Volumen de las campanadas (0 a 1)")]
    [Range(0f, 1f)] public float volumenCampana = 0.85f;

    [Header("3. Estado del Temporizador (Solo Lectura / Referencia)")]
    [Tooltip("Segundos transcurridos dentro de la fase actual")]
    public float segundosTranscurridosEnFase = 0f;

    [Tooltip("Segundos restantes para pasar automáticamente a la siguiente fase")]
    public float segundosRestantesParaCambio = 420f;

    [Tooltip("Indica si actualmente están sonando las campanadas de transición de fase")]
    public bool cambioDeFaseEnProgreso = false;

    [Tooltip("Velocidad con la que la luz y niebla transicionan suavemente al cambiar de fase")]
    public float velocidadTransicionLuz = 1.8f;

    // =========================================================================
    // 4. ESPACIO PARA MODIFICAR LA LUZ DEL ESCENARIO POR FASE
    // =========================================================================

    [Header("4. Luz del Escenario y Efectos Editables por Fase")]
    public ConfiguracionFaseLunar configuracionLunaNueva;
    public ConfiguracionFaseLunar configuracionCuartoCreciente;
    public ConfiguracionFaseLunar configuracionLunaLlena;
    public ConfiguracionFaseLunar configuracionCuartoMenguante;

    // =========================================================================
    // 5. REFERENCIAS DE LA ESCENA Y DEPURACION
    // =========================================================================

    [Header("5. Referencias (Se detectan automáticamente si están vacías)")]
    [Tooltip("Luz direccional principal del escenario (ignora UI_Light)")]
    public Light luzDelEscenario;

    [Tooltip("Controlador del jugador (Caballos / Carroza)")]
    public CrazyCarriageController controladorCarroza;

    [Tooltip("Cámara principal que sigue a la carroza")]
    public Camera camaraPrincipal;

    [Tooltip("Gestor de misiones para detener principales o cerrar secundarias al cambiar de fase")]
    public MissionManager gestorMisiones;

    [Header("6. Herramientas de Desarrollador (Solo Pruebas, No en Juego Final)")]
    [Tooltip("Marca esta casilla solo en el Editor/Desarrollo para reducir cada fase lunar a pocos segundos y escuchar las campanadas")]
    public bool modoDesarrolladorTiempoReducido = false;

    [Tooltip("Duración en segundos de cada fase cuando está activado 'Modo Desarrollador Tiempo Reducido'")]
    [Min(3f)] public float duracionFaseDesarrolladorSegundos = 12f;

    [Tooltip("Tecla opcional de prueba para disparar el cambio de fase con sus 3 campanadas (None = desactivado)")]
    public KeyCode teclaPruebaSiguienteFase = KeyCode.None;

    private MoonPhase ultimaFaseAplicada;
    private float multiplicadorAplicadoActual = -1f;
    private Coroutine corrutinaCambioFaseActual = null;

    // Recursos en tiempo de ejecución
    private Canvas canvasEfectoLunar;
    private RectTransform rectCanvasEfectoLunar;
    private RawImage imagenOscuridadRadial;
    private RawImage imagenTintePantalla;
    private Texture2D texturaLinternaRadial;
    private Material skyboxInstancia;
    private Material skyboxOriginal;
    private bool skyboxTienePropiedadTint;
    private Light focoLuzCarroza;
    private AudioSource fuenteAudioCampana;
    private AudioClip clipCampanaProcedural;

    private static readonly int SkyboxTintPropertyId = Shader.PropertyToID("_Tint");

    // Objetivos de interpolación visual
    private Color colorLuzObjetivo;
    private float intensidadLuzObjetivo;
    private Color colorAmbientalObjetivo;
    private Color colorCieloObjetivo;
    private bool usarNieblaObjetivo;
    private Color colorNieblaObjetivo;
    private float densidadNieblaObjetivo;
    private Color colorFocoObjetivo;
    private float intensidadFocoObjetivo;
    private float rangoFocoObjetivo = 18f;
    private bool tintineoActivoObjetivo;
    private float amplitudTintineoObjetivo;
    private float velocidadTintineoObjetivo = 5.5f;
    private float intensidadLuzBaseActual;
    private float intensidadFocoBaseActual;
    private float rangoFocoBaseActual = 18f;
    private float semillaTintineo;
    private float radioGeneradoActual = -1f;
    private bool iluminacionEnTransicion = false;
    private bool esEscenaPermitidaCache = false;
    private Color colorCieloActualCache = Color.gray;
    private IndicadorFaseLunarHUD indicadorHudCache;

    public static SistemaFasesLunares InstanciaActiva { get; private set; }

    // Respaldo de niebla previa
    private bool nieblaOriginalActiva;
    private FogMode modoNieblaOriginal;
    private Color colorNieblaOriginal;
    private float densidadNieblaOriginal;

    private void Awake()
    {
        InicializarConfiguracionesPorDefectoSiFaltan();
        ActualizarCacheEscenaPermitida();

        if (!esEscenaPermitidaCache)
        {
            enabled = false;
            return;
        }

        InstanciaActiva = this;
    }

    private void Reset()
    {
        InicializarConfiguracionesPorDefectoSiFaltan();
    }

    private void OnValidate()
    {
        InicializarConfiguracionesPorDefectoSiFaltan();

        if (Application.isPlaying && enabled)
        {
            SincronizarTiempoConGlobalTimeManager();
            if (GameManager.Instance != null)
            {
                GameManager.Instance.EstablecerFaseLunar(faseActual);
            }
            AplicarFaseLunar(faseActual, inmediato: false);
        }
        else
        {
            NotificarIndicadorHUD(faseActual);
        }
    }

    private void Start()
    {
        ActualizarCacheEscenaPermitida();
        if (!esEscenaPermitidaCache)
        {
            enabled = false;
            return;
        }

        GuardarNieblaOriginal();
        AutoDetectarReferencias();
        CrearOverlaysVisualesEnPantalla();
        CrearFocoLuzSobreCarroza();
        ConfigurarAudioCampana();
        SincronizarTiempoConGlobalTimeManager();

        semillaTintineo = UnityEngine.Random.Range(0f, 100f);

        if (iniciarEnFaseAleatoria)
        {
            MoonPhase[] todasLasFases = { MoonPhase.New, MoonPhase.Waxing, MoonPhase.Full, MoonPhase.Third };
            faseActual = todasLasFases[UnityEngine.Random.Range(0, todasLasFases.Length)];
            Debug.Log($"[SistemaFasesLunares] Fase inicial aleatoria elegida: {faseActual}. Luego continuará en orden cronológico.");
        }

        if (iniciarEnPuntoOrigen)
        {
            TransportarJugadorAOrigen();
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.EstablecerFaseLunar(faseActual);
        }

        segundosTranscurridosEnFase = 0f;
        segundosRestantesParaCambio = ObtenerDuracionActualFaseEnSegundos();
        AplicarFaseLunar(faseActual, inmediato: true);
    }

    private void OnDestroy()
    {
        if (InstanciaActiva == this) InstanciaActiva = null;

        if (skyboxOriginal != null && RenderSettings.skybox == skyboxInstancia)
        {
            RenderSettings.skybox = skyboxOriginal;
        }

        if (skyboxInstancia != null) Destroy(skyboxInstancia);
        if (texturaLinternaRadial != null) Destroy(texturaLinternaRadial);
        if (clipCampanaProcedural != null) Destroy(clipCampanaProcedural);

        RenderSettings.fog = nieblaOriginalActiva;
        RenderSettings.fogMode = modoNieblaOriginal;
        RenderSettings.fogColor = colorNieblaOriginal;
        RenderSettings.fogDensity = densidadNieblaOriginal;

        if (controladorCarroza != null)
        {
            controladorCarroza.AplicarMultiplicadorVelocidadLunar(1f);
        }
    }

    private void Update()
    {
        if (!esEscenaPermitidaCache) return;

        // Detectar cambio manual desde Inspector o GameManager incluso si el juego está en pausa
        if (!cambioDeFaseEnProgreso)
        {
            if (faseActual != ultimaFaseAplicada)
            {
                segundosTranscurridosEnFase = 0f;
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.EstablecerFaseLunar(faseActual);
                }
                AplicarFaseLunar(faseActual, inmediato: false);
            }
            else if (GameManager.Instance != null && GameManager.Instance.currentMoonPhase != ultimaFaseAplicada)
            {
                faseActual = GameManager.Instance.currentMoonPhase;
                segundosTranscurridosEnFase = 0f;
                AplicarFaseLunar(faseActual, inmediato: false);
            }
        }

        if (Time.timeScale <= 0.0001f) return;

        // Tecla opcional de prueba para disparar el cambio con las 3 campanadas
        if (!cambioDeFaseEnProgreso && teclaPruebaSiguienteFase != KeyCode.None && SePresionoTeclaPrueba())
        {
            IniciarCambioDeFaseConCampanas();
        }

        // Temporizador continuo: 7 minutos en juego normal, o segundos reducidos solo en Editor/Desarrollo si está marcado
        if (avanzarAutomaticamente && !cambioDeFaseEnProgreso)
        {
            float duracionSegundos = ObtenerDuracionActualFaseEnSegundos();
            segundosTranscurridosEnFase += Time.deltaTime;
            segundosRestantesParaCambio = Mathf.Max(0f, duracionSegundos - segundosTranscurridosEnFase);

            if (segundosTranscurridosEnFase >= duracionSegundos)
            {
                IniciarCambioDeFaseConCampanas();
            }
        }

        ActualizarTransicionDeIluminacion();
    }

    private void LateUpdate()
    {
        if (!esEscenaPermitidaCache) return;
        ActualizarPosicionOscuridadSobreCarroza();
        ActualizarPosicionFocoCarroza();
    }

    // =========================================================================
    // VALIDACION DE ESCENA Y CONFIGURACIONES PREDEFINIDAS
    // =========================================================================

    private void ActualizarCacheEscenaPermitida()
    {
        string escenaActiva = SceneManager.GetActiveScene().name;
        esEscenaPermitidaCache = string.Equals(escenaActiva, nombreEscenaPermitida, StringComparison.OrdinalIgnoreCase);
    }

    private void GuardarNieblaOriginal()
    {
        nieblaOriginalActiva = RenderSettings.fog;
        modoNieblaOriginal = RenderSettings.fogMode;
        colorNieblaOriginal = RenderSettings.fogColor;
        densidadNieblaOriginal = RenderSettings.fogDensity;
    }

    /// <summary>
    /// Rellena las 4 fases con valores listos de luz, niebla, foco cercano, campo de visión y velocidad.
    /// </summary>
    public void InicializarConfiguracionesPorDefectoSiFaltan()
    {
        if (configuracionLunaNueva == null || string.IsNullOrEmpty(configuracionLunaNueva.nombreFase))
        {
            configuracionLunaNueva = new ConfiguracionFaseLunar
            {
                nombreFase = "1. Luna Nueva (Fuegos Fatuos + Oscuridad)",
                // Color turquesa #18CDBE (RGB 24, 205, 190) de los fuegos fatuos
                colorLuzEscenario = new Color(0.0941f, 0.8039f, 0.7451f, 1f),
                intensidadLuzEscenario = 0.24f,
                colorLuzAmbiental = new Color(0.018f, 0.085f, 0.080f, 1f),
                colorTinteCielo = new Color(0.04f, 0.20f, 0.19f, 0.5f),
                tinteAmbientePantalla = new Color(0f, 0f, 0f, 0f),
                usarNieblaEscenario = true,
                colorNiebla = new Color(0.008f, 0.042f, 0.040f, 1f),
                densidadNiebla = 0.052f,
                activarOscuridadCampoVision = true,
                radioVisibleAlrededorCarroza = 0.22f,
                opacidadOscuridadExterior = 0.985f,
                colorOscuridadExterior = new Color(0f, 0.012f, 0.014f, 1f),
                colorFocoCarroza = new Color(0.0941f, 0.8039f, 0.7451f, 1f),
                intensidadFocoCarroza = 3.2f,
                rangoFocoCarroza = 18f,
                activarTintineoFuego = true,
                amplitudTintineo = 0.45f,
                velocidadTintineo = 5.5f,
                multiplicadorVelocidadBase = 1.0f
            };
        }

        if (configuracionCuartoCreciente == null || string.IsNullOrEmpty(configuracionCuartoCreciente.nombreFase))
        {
            configuracionCuartoCreciente = new ConfiguracionFaseLunar
            {
                nombreFase = "2. Cuarto Creciente (Luz Nocturna Moderada)",
                colorLuzEscenario = new Color(0.32f, 0.38f, 0.65f, 1f),
                intensidadLuzEscenario = 0.85f,
                colorLuzAmbiental = new Color(0.17f, 0.20f, 0.30f, 1f),
                colorTinteCielo = new Color(0.45f, 0.48f, 0.62f, 0.5f),
                tinteAmbientePantalla = new Color(0f, 0f, 0f, 0f),
                usarNieblaEscenario = true,
                colorNiebla = new Color(0.04f, 0.05f, 0.09f, 1f),
                densidadNiebla = 0.005f,
                activarOscuridadCampoVision = false,
                radioVisibleAlrededorCarroza = 0.35f,
                opacidadOscuridadExterior = 0f,
                colorOscuridadExterior = Color.black,
                intensidadFocoCarroza = 0f,
                rangoFocoCarroza = 15f,
                multiplicadorVelocidadBase = 1.05f
            };
        }

        if (configuracionLunaLlena == null || string.IsNullOrEmpty(configuracionLunaLlena.nombreFase))
        {
            configuracionLunaLlena = new ConfiguracionFaseLunar
            {
                nombreFase = "3. Luna Llena (Color Amarillento Cálido + Mayor Velocidad)",
                colorLuzEscenario = new Color(1.0f, 0.86f, 0.50f, 1f),
                intensidadLuzEscenario = 1.45f,
                colorLuzAmbiental = new Color(0.44f, 0.36f, 0.20f, 1f),
                colorTinteCielo = new Color(0.85f, 0.72f, 0.42f, 0.5f),
                tinteAmbientePantalla = new Color(1.0f, 0.84f, 0.36f, 0.10f),
                usarNieblaEscenario = true,
                colorNiebla = new Color(0.30f, 0.25f, 0.14f, 1f),
                densidadNiebla = 0.004f,
                activarOscuridadCampoVision = false,
                radioVisibleAlrededorCarroza = 0.50f,
                opacidadOscuridadExterior = 0f,
                colorOscuridadExterior = Color.black,
                intensidadFocoCarroza = 0f,
                rangoFocoCarroza = 15f,
                multiplicadorVelocidadBase = 1.35f
            };
        }

        if (configuracionCuartoMenguante == null || string.IsNullOrEmpty(configuracionCuartoMenguante.nombreFase))
        {
            configuracionCuartoMenguante = new ConfiguracionFaseLunar
            {
                nombreFase = "4. Cuarto Menguante (Luz Azul Tenue)",
                colorLuzEscenario = new Color(0.22f, 0.20f, 0.48f, 1f),
                intensidadLuzEscenario = 0.65f,
                colorLuzAmbiental = new Color(0.13f, 0.13f, 0.24f, 1f),
                colorTinteCielo = new Color(0.36f, 0.35f, 0.52f, 0.5f),
                tinteAmbientePantalla = new Color(0f, 0f, 0f, 0f),
                usarNieblaEscenario = true,
                colorNiebla = new Color(0.03f, 0.03f, 0.07f, 1f),
                densidadNiebla = 0.009f,
                activarOscuridadCampoVision = false,
                radioVisibleAlrededorCarroza = 0.35f,
                opacidadOscuridadExterior = 0f,
                colorOscuridadExterior = Color.black,
                intensidadFocoCarroza = 0f,
                rangoFocoCarroza = 15f,
                multiplicadorVelocidadBase = 1.0f
            };
        }
    }

    // =========================================================================
    // TRANSICION DE FASE CON 3 CAMPANADAS, RETORNO A ORIGEN Y MISIONES
    // =========================================================================

    /// <summary>
    /// Inicia el cambio de fase haciendo sonar la campana 3 veces y, al terminar,
    /// aplica la nueva fase, devuelve al jugador a Origen y resuelve la misión activa.
    /// </summary>
    [ContextMenu("Probar Cambio de Fase con 3 Campanadas")]
    public void IniciarCambioDeFaseConCampanas()
    {
        if (cambioDeFaseEnProgreso) return;
        corrutinaCambioFaseActual = StartCoroutine(CorrutinaCambioDeFaseConCampanas());
    }

    private IEnumerator CorrutinaCambioDeFaseConCampanas()
    {
        cambioDeFaseEnProgreso = true;

        int golpes = Mathf.Max(1, cantidadCampanadas);
        AudioClip clipCampana = ObtenerClipCampana();

        Debug.Log($"[SistemaFasesLunares] Cambio de fase lunar inminente: sonando {golpes} campanadas...");

        for (int i = 0; i < golpes; i++)
        {
            if (fuenteAudioCampana != null && clipCampana != null)
            {
                fuenteAudioCampana.PlayOneShot(clipCampana, volumenCampana);
            }

            if (i < golpes - 1)
            {
                yield return new WaitForSeconds(Mathf.Max(0.2f, intervaloEntreCampanadas));
            }
            else
            {
                yield return new WaitForSeconds(Mathf.Clamp(intervaloEntreCampanadas * 0.65f, 0.3f, 1.2f));
            }
        }

        // Completar cambio a la siguiente fase en orden cronológico
        AvanzarASiguienteFase();

        // Al completarse el cambio de fase, devolver al jugador al punto Origen
        if (volverAOrigenAlCambiarFase)
        {
            TransportarJugadorAOrigen();
        }

        // Detener Misión Principal (para volver a aceptarla) o terminar Secundaria asignando su puntaje
        if (gestorMisiones == null) gestorMisiones = FindAnyObjectByType<MissionManager>();
        if (gestorMisiones != null)
        {
            gestorMisiones.GestionarMisionPorCambioDeFaseLunar();
        }

        cambioDeFaseEnProgreso = false;
        corrutinaCambioFaseActual = null;
    }

    /// <summary>
    /// Avanza cronológicamente a la siguiente fase lunar:
    /// Luna Nueva -> Cuarto Creciente -> Luna Llena -> Cuarto Menguante -> Luna Nueva.
    /// </summary>
    public void AvanzarASiguienteFase()
    {
        switch (faseActual)
        {
            case MoonPhase.New: faseActual = MoonPhase.Waxing; break;
            case MoonPhase.Waxing: faseActual = MoonPhase.Full; break;
            case MoonPhase.Full: faseActual = MoonPhase.Third; break;
            case MoonPhase.Third: faseActual = MoonPhase.New; break;
        }

        segundosTranscurridosEnFase = 0f;
        segundosRestantesParaCambio = ObtenerDuracionActualFaseEnSegundos();

        if (GameManager.Instance != null)
        {
            GameManager.Instance.EstablecerFaseLunar(faseActual);
        }

        if (GlobalTimeManager.Instance != null)
        {
            GlobalTimeManager.Instance.currentHour = 21f;
        }

        AplicarFaseLunar(faseActual, inmediato: false);
    }

    public void CambiarAFaseLunar(MoonPhase nuevaFase, bool inmediato = false)
    {
        faseActual = nuevaFase;
        segundosTranscurridosEnFase = 0f;
        segundosRestantesParaCambio = ObtenerDuracionActualFaseEnSegundos();

        if (GameManager.Instance != null)
        {
            GameManager.Instance.EstablecerFaseLunar(faseActual);
        }

        AplicarFaseLunar(faseActual, inmediato);
    }

    /// <summary>
    /// Devuelve al carruaje (caballos y carroza) y a la cámara al punto "Origen".
    /// </summary>
    [ContextMenu("Transportar Jugador a Origen")]
    public void TransportarJugadorAOrigen()
    {
        AutoDetectarReferencias();
        if (puntoOrigen == null || controladorCarroza == null) return;

        controladorCarroza.TeletransportarAPunto(puntoOrigen.position, puntoOrigen.rotation);

        if (camaraPrincipal != null)
        {
            CameraTopDown camTopDown = camaraPrincipal.GetComponent<CameraTopDown>();
            if (camTopDown != null)
            {
                camTopDown.ReposicionarAlObjetivoInmediatamente();
            }
        }

        Debug.Log($"[SistemaFasesLunares] Jugador reubicado en el punto '{puntoOrigen.name}' ({puntoOrigen.position}).");
    }

    public ConfiguracionFaseLunar ObtenerConfiguracionDeFase(MoonPhase fase)
    {
        switch (fase)
        {
            case MoonPhase.New: return configuracionLunaNueva;
            case MoonPhase.Waxing: return configuracionCuartoCreciente;
            case MoonPhase.Full: return configuracionLunaLlena;
            case MoonPhase.Third: return configuracionCuartoMenguante;
            default: return configuracionLunaNueva;
        }
    }

    /// <summary>
    /// Aplica luz del escenario, niebla 3D, foco cercano sobre la carroza, oscuridad de campo de visión
    /// (Luna Nueva), tinte cálido amarillento y velocidad base del jugador (Luna Llena).
    /// </summary>
    public void AplicarFaseLunar(MoonPhase fase, bool inmediato)
    {
        AutoDetectarReferencias();
        ConfiguracionFaseLunar cfg = ObtenerConfiguracionDeFase(fase);
        ultimaFaseAplicada = fase;

        if (cfg == null) return;

        // 1. Objetivos de iluminación, niebla 3D, foco de carroza y tintineo
        colorLuzObjetivo = cfg.colorLuzEscenario;
        intensidadLuzObjetivo = cfg.intensidadLuzEscenario;
        colorAmbientalObjetivo = cfg.colorLuzAmbiental;
        colorCieloObjetivo = cfg.colorTinteCielo;
        usarNieblaObjetivo = cfg.usarNieblaEscenario;
        colorNieblaObjetivo = cfg.colorNiebla;
        densidadNieblaObjetivo = cfg.densidadNiebla;
        colorFocoObjetivo = cfg.colorFocoCarroza;
        intensidadFocoObjetivo = cfg.activarOscuridadCampoVision ? Mathf.Max(0f, cfg.intensidadFocoCarroza) : 0f;
        rangoFocoObjetivo = Mathf.Max(5f, cfg.rangoFocoCarroza);
        tintineoActivoObjetivo = cfg.activarTintineoFuego;
        amplitudTintineoObjetivo = cfg.amplitudTintineo;
        velocidadTintineoObjetivo = Mathf.Max(0.5f, cfg.velocidadTintineo);

        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fog = usarNieblaObjetivo;

        if (inmediato)
        {
            iluminacionEnTransicion = false;
            intensidadLuzBaseActual = intensidadLuzObjetivo;
            intensidadFocoBaseActual = intensidadFocoObjetivo;
            rangoFocoBaseActual = rangoFocoObjetivo;
            float factorTintineo = tintineoActivoObjetivo ? CalcularFactorTintineoFuego() : 1f;

            if (luzDelEscenario != null)
            {
                luzDelEscenario.color = colorLuzObjetivo;
                luzDelEscenario.intensity = intensidadLuzBaseActual * factorTintineo;
            }

            RenderSettings.ambientLight = colorAmbientalObjetivo;
            RenderSettings.fogColor = colorNieblaObjetivo;
            RenderSettings.fogDensity = densidadNieblaObjetivo;
            AplicarTinteSkybox(colorCieloObjetivo);

            if (focoLuzCarroza != null)
            {
                focoLuzCarroza.color = colorFocoObjetivo;
                focoLuzCarroza.intensity = intensidadFocoBaseActual * factorTintineo;
                focoLuzCarroza.range = rangoFocoBaseActual * Mathf.Lerp(1f, factorTintineo, 0.25f);
                focoLuzCarroza.enabled = intensidadFocoBaseActual > 0.01f;
            }
        }
        else
        {
            iluminacionEnTransicion = true;
        }

        // 2. Velocidad base de la carroza (aumentada en Luna Llena, normal en las demás)
        if (controladorCarroza != null && !Mathf.Approximately(multiplicadorAplicadoActual, cfg.multiplicadorVelocidadBase))
        {
            multiplicadorAplicadoActual = cfg.multiplicadorVelocidadBase;
            controladorCarroza.AplicarMultiplicadorVelocidadLunar(cfg.multiplicadorVelocidadBase);
        }

        // 3. Efecto de oscuridad alrededor de la carroza (Luna Nueva)
        if (imagenOscuridadRadial != null)
        {
            if (cfg.activarOscuridadCampoVision)
            {
                AsegurarTexturaRadialActualizada(cfg.radioVisibleAlrededorCarroza);
                Color colorOverlay = cfg.colorOscuridadExterior;
                colorOverlay.a = cfg.opacidadOscuridadExterior;
                imagenOscuridadRadial.color = colorOverlay;
                imagenOscuridadRadial.gameObject.SetActive(true);
            }
            else
            {
                imagenOscuridadRadial.gameObject.SetActive(false);
            }
        }

        // 4. Tinte ambiental cálido/amarillento en pantalla (Luna Llena)
        if (imagenTintePantalla != null)
        {
            bool usarTinte = cfg.tinteAmbientePantalla.a > 0.005f;
            imagenTintePantalla.color = cfg.tinteAmbientePantalla;
            imagenTintePantalla.gameObject.SetActive(usarTinte);
        }

        NotificarIndicadorHUD(fase);

        Debug.Log($"[SistemaFasesLunares] Fase activa: {cfg.nombreFase} (Velocidad x{cfg.multiplicadorVelocidadBase:F2})");
    }

    private void NotificarIndicadorHUD(MoonPhase fase)
    {
        if (indicadorHudCache == null)
        {
            indicadorHudCache = FindAnyObjectByType<IndicadorFaseLunarHUD>();
        }
        if (indicadorHudCache != null)
        {
            indicadorHudCache.EstablecerFase(fase);
        }
    }

    // =========================================================================
    // DETECCION DE REFERENCIAS Y TRANSICION DE LUZ / NIEBLA / FOCO
    // =========================================================================

    private void AutoDetectarReferencias()
    {
        if (controladorCarroza == null)
        {
            controladorCarroza = FindAnyObjectByType<CrazyCarriageController>();
        }

        if (gestorMisiones == null)
        {
            gestorMisiones = FindAnyObjectByType<MissionManager>();
        }

        if (puntoOrigen == null)
        {
            GameObject objOrigen = GameObject.Find("Origen");
            if (objOrigen != null)
            {
                puntoOrigen = objOrigen.transform;
            }
            else if (controladorCarroza != null)
            {
                GameObject nuevoOrigen = new GameObject("Origen");
                nuevoOrigen.transform.position = controladorCarroza.transform.position;
                nuevoOrigen.transform.rotation = controladorCarroza.transform.rotation;
                puntoOrigen = nuevoOrigen.transform;
            }
        }

        if (camaraPrincipal == null)
        {
            camaraPrincipal = Camera.main;
            if (camaraPrincipal == null)
            {
                CameraTopDown topDown = FindAnyObjectByType<CameraTopDown>();
                if (topDown != null) camaraPrincipal = topDown.GetComponent<Camera>();
            }
        }

        if (luzDelEscenario == null)
        {
            Light[] luces = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
            foreach (Light luz in luces)
            {
                if (luz == null || luz.type != LightType.Directional) continue;
                if (luz.name == "UI_Light" || luz.cullingMask == (1 << 5)) continue;

                luzDelEscenario = luz;
                break;
            }
        }
    }

    private void SincronizarTiempoConGlobalTimeManager()
    {
        if (GlobalTimeManager.Instance != null)
        {
            GlobalTimeManager.Instance.duracionFaseLunarMinutos = duracionFaseEnMinutos;
            GlobalTimeManager.Instance.RecalcularSegundosPorHora();
            GlobalTimeManager.Instance.isTimePaused = false;
        }
    }

    private void ActualizarTransicionDeIluminacion()
    {
        if (!iluminacionEnTransicion && !tintineoActivoObjetivo)
        {
            return;
        }

        float factorTintineo = tintineoActivoObjetivo ? CalcularFactorTintineoFuego() : 1f;

        if (iluminacionEnTransicion)
        {
            float paso = Mathf.Clamp01(Time.deltaTime * Mathf.Max(0.2f, velocidadTransicionLuz));

            intensidadLuzBaseActual = Mathf.Lerp(intensidadLuzBaseActual, intensidadLuzObjetivo, paso);
            intensidadFocoBaseActual = Mathf.Lerp(intensidadFocoBaseActual, intensidadFocoObjetivo, paso);
            rangoFocoBaseActual = Mathf.Lerp(rangoFocoBaseActual, rangoFocoObjetivo, paso);

            if (luzDelEscenario != null)
            {
                luzDelEscenario.color = Color.Lerp(luzDelEscenario.color, colorLuzObjetivo, paso);
            }

            RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, colorAmbientalObjetivo, paso);
            RenderSettings.fog = usarNieblaObjetivo;
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, colorNieblaObjetivo, paso);
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, densidadNieblaObjetivo, paso);

            if (focoLuzCarroza != null)
            {
                focoLuzCarroza.color = Color.Lerp(focoLuzCarroza.color, colorFocoObjetivo, paso);
                focoLuzCarroza.enabled = intensidadFocoBaseActual > 0.02f;
            }

            if (skyboxInstancia != null && skyboxTienePropiedadTint)
            {
                colorCieloActualCache = Color.Lerp(colorCieloActualCache, colorCieloObjetivo, paso);
                skyboxInstancia.SetColor(SkyboxTintPropertyId, colorCieloActualCache);
            }

            bool convergio =
                Mathf.Abs(intensidadLuzBaseActual - intensidadLuzObjetivo) < 0.002f &&
                Mathf.Abs(intensidadFocoBaseActual - intensidadFocoObjetivo) < 0.002f &&
                Mathf.Abs(RenderSettings.fogDensity - densidadNieblaObjetivo) < 0.0002f;

            if (convergio)
            {
                intensidadLuzBaseActual = intensidadLuzObjetivo;
                intensidadFocoBaseActual = intensidadFocoObjetivo;
                rangoFocoBaseActual = rangoFocoObjetivo;
                if (luzDelEscenario != null) luzDelEscenario.color = colorLuzObjetivo;
                RenderSettings.ambientLight = colorAmbientalObjetivo;
                RenderSettings.fogColor = colorNieblaObjetivo;
                RenderSettings.fogDensity = densidadNieblaObjetivo;
                if (focoLuzCarroza != null)
                {
                    focoLuzCarroza.color = colorFocoObjetivo;
                    focoLuzCarroza.enabled = intensidadFocoBaseActual > 0.02f;
                }
                if (skyboxInstancia != null && skyboxTienePropiedadTint)
                {
                    colorCieloActualCache = colorCieloObjetivo;
                    skyboxInstancia.SetColor(SkyboxTintPropertyId, colorCieloActualCache);
                }
                iluminacionEnTransicion = false;
            }
        }

        if (luzDelEscenario != null)
        {
            luzDelEscenario.intensity = Mathf.Max(0f, intensidadLuzBaseActual * factorTintineo);
        }

        if (focoLuzCarroza != null && focoLuzCarroza.enabled)
        {
            focoLuzCarroza.intensity = Mathf.Max(0f, intensidadFocoBaseActual * factorTintineo);
            focoLuzCarroza.range = Mathf.Max(2f, rangoFocoBaseActual * Mathf.Lerp(1f, factorTintineo, 0.25f));
        }
    }

    /// <summary>
    /// Simula el tintineo orgánico de fuentes de fuego (fuegos fatuos) subiendo y bajando
    /// su intensidad de forma viva e irregular.
    /// </summary>
    private float CalcularFactorTintineoFuego()
    {
        float t = Time.time * Mathf.Max(0.5f, velocidadTintineoObjetivo);
        float ruido = Mathf.PerlinNoise(semillaTintineo, t);
        float ondaSuave = Mathf.Sin(t * 2.3f) * 0.30f + Mathf.Sin(t * 5.7f + 1.1f) * 0.20f;
        float variacionNormalizada = ((ruido - 0.5f) * 1.4f) + ondaSuave;
        return Mathf.Clamp(1f + (variacionNormalizada * amplitudTintineoObjetivo), 0.15f, 1.85f);
    }

    private void AplicarTinteSkybox(Color tint)
    {
        if (RenderSettings.skybox == null) return;

        if (skyboxInstancia == null)
        {
            skyboxOriginal = RenderSettings.skybox;
            skyboxInstancia = new Material(skyboxOriginal);
            skyboxTienePropiedadTint = skyboxInstancia.HasProperty(SkyboxTintPropertyId);
            RenderSettings.skybox = skyboxInstancia;
        }

        colorCieloActualCache = tint;
        if (skyboxTienePropiedadTint)
        {
            skyboxInstancia.SetColor(SkyboxTintPropertyId, tint);
        }
    }

    private void CrearFocoLuzSobreCarroza()
    {
        if (focoLuzCarroza != null) return;

        GameObject objFoco = new GameObject("FocoNocturnoCarroza");
        objFoco.transform.SetParent(transform, false);
        focoLuzCarroza = objFoco.AddComponent<Light>();
        focoLuzCarroza.type = LightType.Point;
        focoLuzCarroza.color = new Color(0.0941f, 0.8039f, 0.7451f, 1f);
        focoLuzCarroza.intensity = 0f;
        focoLuzCarroza.range = 18f;
        focoLuzCarroza.cullingMask = ~(1 << 5); // Nunca iluminar la capa UI
        focoLuzCarroza.enabled = false;
    }

    private void ActualizarPosicionFocoCarroza()
    {
        if (focoLuzCarroza == null || !focoLuzCarroza.enabled || controladorCarroza == null) return;

        Vector3 centro = controladorCarroza.transform.position;
        if (controladorCarroza.carrozaTransform != null)
        {
            centro = Vector3.Lerp(controladorCarroza.transform.position, controladorCarroza.carrozaTransform.position, 0.45f);
        }

        focoLuzCarroza.transform.position = centro + Vector3.up * 4.2f;
    }

    // =========================================================================
    // AUDIO DE CAMPANA (3 CAMPANADAS AL CAMBIAR DE FASE)
    // =========================================================================

    private void ConfigurarAudioCampana()
    {
        if (fuenteAudioCampana != null) return;

        fuenteAudioCampana = gameObject.AddComponent<AudioSource>();
        fuenteAudioCampana.playOnAwake = false;
        fuenteAudioCampana.loop = false;
        fuenteAudioCampana.spatialBlend = 0f;
    }

    private AudioClip ObtenerClipCampana()
    {
        if (sonidoCampanaCambioFase != null) return sonidoCampanaCambioFase;
        if (clipCampanaProcedural == null) clipCampanaProcedural = GenerarClipCampanaProcedural();
        return clipCampanaProcedural;
    }

    /// <summary>
    /// Genera una campana metálica de iglesia en memoria por si aún no se asignó un archivo MP3/WAV en el Inspector.
    /// </summary>
    private AudioClip GenerarClipCampanaProcedural()
    {
        const int frecuenciaMuestreo = 44100;
        const float duracion = 1.6f;
        int totalMuestras = Mathf.RoundToInt(frecuenciaMuestreo * duracion);
        float[] muestras = new float[totalMuestras];

        float fBase = 330f; // Nota Mi grave cálida
        for (int i = 0; i < totalMuestras; i++)
        {
            float t = (float)i / frecuenciaMuestreo;
            float ataque = Mathf.Clamp01(t / 0.012f);
            float decaimiento = Mathf.Exp(-t * 2.6f);

            // Armónicos típicos de campana de bronce
            float golpe =
                Mathf.Sin(2f * Mathf.PI * fBase * t) * 0.50f +
                Mathf.Sin(2f * Mathf.PI * (fBase * 2.0f) * t) * 0.25f * Mathf.Exp(-t * 1.4f) +
                Mathf.Sin(2f * Mathf.PI * (fBase * 2.4f) * t) * 0.18f * Mathf.Exp(-t * 2.2f) +
                Mathf.Sin(2f * Mathf.PI * (fBase * 3.0f) * t) * 0.12f * Mathf.Exp(-t * 3.4f) +
                Mathf.Sin(2f * Mathf.PI * (fBase * 4.1f) * t) * 0.07f * Mathf.Exp(-t * 5.0f);

            muestras[i] = Mathf.Clamp(golpe * ataque * decaimiento * 0.7f, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("CampanaCambioFase_Procedural", totalMuestras, 1, frecuenciaMuestreo, false);
        clip.SetData(muestras, 0);
        return clip;
    }

    // =========================================================================
    // EFECTO VISUAL EN PANTALLA (LUNA NUEVA Y TINTE CALIDO LUNA LLENA)
    // =========================================================================

    private void CrearOverlaysVisualesEnPantalla()
    {
        if (canvasEfectoLunar != null) return;

        GameObject canvasObj = new GameObject("CanvasEfectoFaseLunar");
        canvasEfectoLunar = canvasObj.AddComponent<Canvas>();
        rectCanvasEfectoLunar = canvasObj.GetComponent<RectTransform>();

        Camera camUI = null;
        GameObject objCamUI = GameObject.Find("UI_Camera");
        if (objCamUI != null) camUI = objCamUI.GetComponent<Camera>();

        if (camUI != null)
        {
            canvasEfectoLunar.renderMode = RenderMode.ScreenSpaceCamera;
            canvasEfectoLunar.worldCamera = camUI;
            canvasEfectoLunar.planeDistance = 65f;
            canvasObj.layer = 5;
        }
        else
        {
            canvasEfectoLunar.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        canvasEfectoLunar.sortingOrder = -20;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        // 1. Capa de tinte cálido amarillento (para Luna Llena)
        GameObject tinteObj = new GameObject("TinteAmbienteLunar");
        tinteObj.transform.SetParent(canvasObj.transform, false);
        tinteObj.layer = canvasObj.layer;
        imagenTintePantalla = tinteObj.AddComponent<RawImage>();
        imagenTintePantalla.raycastTarget = false;

        RectTransform rtTinte = imagenTintePantalla.rectTransform;
        rtTinte.anchorMin = Vector2.zero;
        rtTinte.anchorMax = Vector2.one;
        rtTinte.offsetMin = Vector2.zero;
        rtTinte.offsetMax = Vector2.zero;
        tinteObj.SetActive(false);

        // 2. Capa de oscuridad con halo circular transparente alrededor de la carroza (para Luna Nueva)
        GameObject oscuridadObj = new GameObject("OscuridadCampoVisionLunar");
        oscuridadObj.transform.SetParent(canvasObj.transform, false);
        oscuridadObj.layer = canvasObj.layer;
        imagenOscuridadRadial = oscuridadObj.AddComponent<RawImage>();
        imagenOscuridadRadial.raycastTarget = false;

        RectTransform rtOsc = imagenOscuridadRadial.rectTransform;
        rtOsc.anchorMin = new Vector2(0.5f, 0.5f);
        rtOsc.anchorMax = new Vector2(0.5f, 0.5f);
        rtOsc.pivot = new Vector2(0.5f, 0.5f);
        rtOsc.sizeDelta = new Vector2(4600f, 4600f);
        rtOsc.anchoredPosition = Vector2.zero;
        oscuridadObj.SetActive(false);
    }

    private void AsegurarTexturaRadialActualizada(float radioVisiblePantalla)
    {
        if (imagenOscuridadRadial == null) return;
        if (texturaLinternaRadial != null && Mathf.Approximately(radioGeneradoActual, radioVisiblePantalla)) return;

        radioGeneradoActual = radioVisiblePantalla;

        if (texturaLinternaRadial != null) Destroy(texturaLinternaRadial);

        const int resolucion = 256;
        texturaLinternaRadial = new Texture2D(resolucion, resolucion, TextureFormat.RGBA32, false);
        texturaLinternaRadial.wrapMode = TextureWrapMode.Clamp;
        texturaLinternaRadial.filterMode = FilterMode.Bilinear;

        // Zona central nítida sobre la carroza + borde sombreado definido hacia negro total
        float radioInteriorUV = Mathf.Clamp(radioVisiblePantalla * (1080f / 4600f) * 1.1f, 0.02f, 0.25f);
        float anchoDegradadoUV = radioInteriorUV * 0.72f;

        Color32[] pixeles = new Color32[resolucion * resolucion];
        for (int y = 0; y < resolucion; y++)
        {
            float v = (y + 0.5f) / resolucion - 0.5f;
            for (int x = 0; x < resolucion; x++)
            {
                float u = (x + 0.5f) / resolucion - 0.5f;
                float distancia = Mathf.Sqrt((u * u) + (v * v));

                float t = Mathf.Clamp01((distancia - radioInteriorUV) / Mathf.Max(0.001f, anchoDegradadoUV));
                float alfa = Mathf.Pow(Mathf.SmoothStep(0f, 1f, t), 0.78f);
                byte alfaByte = (byte)Mathf.RoundToInt(alfa * 255f);

                pixeles[(y * resolucion) + x] = new Color32(255, 255, 255, alfaByte);
            }
        }

        texturaLinternaRadial.SetPixels32(pixeles);
        texturaLinternaRadial.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        imagenOscuridadRadial.texture = texturaLinternaRadial;
    }

    private void ActualizarPosicionOscuridadSobreCarroza()
    {
        if (imagenOscuridadRadial == null || !imagenOscuridadRadial.gameObject.activeSelf) return;
        if (camaraPrincipal == null || rectCanvasEfectoLunar == null) return;

        Transform objetivo = controladorCarroza != null
            ? (controladorCarroza.carrozaTransform != null ? controladorCarroza.carrozaTransform : controladorCarroza.transform)
            : null;

        if (objetivo == null) return;

        Vector3 puntoMundo = objetivo.position + Vector3.up * 0.8f;
        if (controladorCarroza != null && controladorCarroza.carrozaTransform != null)
        {
            puntoMundo = Vector3.Lerp(controladorCarroza.transform.position, controladorCarroza.carrozaTransform.position, 0.55f) + Vector3.up * 0.8f;
        }

        Vector3 viewport = camaraPrincipal.WorldToViewportPoint(puntoMundo);
        if (viewport.z < 0f) return;

        Vector2 tamanoCanvas = rectCanvasEfectoLunar.rect.size;
        Vector2 posEnCanvas = new Vector2(
            (viewport.x - 0.5f) * tamanoCanvas.x,
            (viewport.y - 0.5f) * tamanoCanvas.y
        );

        imagenOscuridadRadial.rectTransform.anchoredPosition = posEnCanvas;
    }

    private float ObtenerDuracionActualFaseEnSegundos()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (modoDesarrolladorTiempoReducido)
        {
            return Mathf.Max(3f, duracionFaseDesarrolladorSegundos);
        }
#endif
        return Mathf.Max(0.1f, duracionFaseEnMinutos) * 60f;
    }

    private bool SePresionoTeclaPrueba()
    {
        try
        {
            if (Input.GetKeyDown(teclaPruebaSiguienteFase)) return true;
        }
        catch { }

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && teclaPruebaSiguienteFase == KeyCode.N && Keyboard.current.nKey.wasPressedThisFrame)
        {
            return true;
        }
#endif
        return false;
    }
}
