using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Sistema de Radio y Sonido Ambiental de Carreta (RadioGame).
/// - Reproduce canciones aleatorias de la carpeta 'Pasado' en las escenas: Prologo y Tutorial.
/// - Reproduce 'Cueca Tierra Adentro' en la escena: Title Card / TitleCard.
/// - Reproduce canciones aleatorias de la carpeta 'Actualidad' en la escena: Talca Actual.
/// - Funciona estilo radio: cambia entre canciones aleatorias sin quedarse fija en una sola,
///   con transiciones suaves (fade) y pequeños momentos de silencio donde solo suena la carreta.
/// - Reproduce 'SonidoCarreta.mp3' a volumen bajo mientras la carreta avanza.
/// </summary>
public class RadioGame : MonoBehaviour
{
    public static RadioGame Instance { get; private set; }

    public enum ModoRadio
    {
        Ninguno = 0,
        Pasado = 1,
        TitleCardCueca = 2,
        Actualidad = 3,
        PrologoSendero = 4
    }

    // =========================================================================
    // 1. LISTAS DE MUSICA (CARPETAS PASADO Y ACTUALIDAD)
    // =========================================================================

    [Header("1. Listas de Música (Carpetas Pasado y Actualidad)")]
    [Tooltip("Canción específica para la escena Prologo (Sendero_de_piedra de la carpeta Pasado)")]
    public AudioClip cancionPrologo;

    [Tooltip("Canciones aleatorias de la carpeta Assets/Musica/Pasado (para Tutorial)")]
    public List<AudioClip> cancionesPasado = new List<AudioClip>();

    [Tooltip("Canción exclusiva para la escena Title Card (Cueca Tierra Adentro de la carpeta Pasado)")]
    public AudioClip cancionTitleCard;

    [Tooltip("Canciones aleatorias de la carpeta Assets/Musica/Actualidad (para Talca Actual)")]
    public List<AudioClip> cancionesActualidad = new List<AudioClip>();

    // =========================================================================
    // 2. SONIDO DE LA CARRETA AL AVANZAR
    // =========================================================================

    [Header("2. Sonido de la Carreta al Avanzar (SonidoCarreta.mp3)")]
    [Tooltip("Audio de la carreta avanzando (Assets/Musica/Sonidos extras/SonidoCarreta.mp3)")]
    public AudioClip sonidoCarretaClip;

    [Tooltip("Volumen máximo del sonido de la carreta (claro y agradable sobre la música ambiental)")]
    [Range(0f, 1f)] public float volumenMaximoCarreta = 0.78f;

    [Tooltip("Velocidad mínima de la carreta para empezar a sonar")]
    public float velocidadMinimaParaSonar = 0.35f;

    [Tooltip("Velocidad a la que el sonido de la carreta alcanza su volumen máximo configurado")]
    public float velocidadParaVolumenMaximo = 11f;

    [Tooltip("Qué tan rápido sube o baja el volumen de la carreta al acelerar o frenar")]
    public float suavizadoVolumenCarreta = 6.0f;

    // =========================================================================
    // 3. CONFIGURACION ESTILO RADIO (TRANSICIONES Y SILENCIOS)
    // =========================================================================

    [Header("3. Configuración Estilo Radio (Transiciones y Silencios)")]
    [Tooltip("Volumen general de la música de la radio (suave / ambiental para que se distinga la carreta)")]
    [Range(0f, 1f)] public float volumenMusicaRadio = 0.22f;

    [Tooltip("Duración en segundos del fade de entrada/salida al cambiar de canción o escena")]
    public float tiempoFadeEntreCanciones = 1.8f;

    [Tooltip("Tiempo mínimo de silencio (en segundos) entre canciones donde solo suena la carreta")]
    public float tiempoSilencioMinimo = 2.0f;

    [Tooltip("Tiempo máximo de silencio (en segundos) entre canciones donde solo suena la carreta")]
    public float tiempoSilencioMaximo = 5.5f;

    [Tooltip("Opcional: si es mayor a 0, cambia de canción tras estos segundos aunque no haya terminado (0 = reproduce la canción completa antes de saltar a otra)")]
    public float duracionMaximaPorCancion = 0f;

    [Tooltip("Factor de volumen al que baja la radio durante diálogos o menú de pausa")]
    [Range(0f, 1f)] public float factorVolumenEnDialogo = 0.25f;

    [Tooltip("Si está activo, en Title Card vuelve a sonar 'Cueca Tierra Adentro' si termina")]
    public bool repetirCuecaEnTitleCard = true;

    [Header("3b. Sonidos de Botones / Interfaz (ClickGenerico (mp3cut.net).mp3)")]
    [Tooltip("Audio de click que suena al pasar el mouse y al presionar cualquier botón en el juego")]
    public AudioClip sonidoClickUI;

    [Tooltip("Si está activo, todos los botones de la interfaz en todo el juego reproducen el sonido de click")]
    public bool habilitarSonidosBotonesUI = true;

    [Tooltip("Volumen al presionar un botón de la interfaz")]
    [Range(0f, 1.5f)] public float volumenClickUI = 1.0f;

    [Tooltip("Multiplicador de volumen al pasar el mouse sobre un botón (hover)")]
    [Range(0f, 1f)] public float factorVolumenHover = 0.85f;

    // =========================================================================
    // 4. ESTADO ACTUAL DE LA RADIO (SOLO LECTURA)
    // =========================================================================

    [Header("4. Estado Actual (Solo Lectura)")]
    public ModoRadio modoActual = ModoRadio.Ninguno;
    public string nombreEscenaActual = "";
    public string cancionActualNombre = "";
    public bool enPausaDeSilencio = false;
    public float tiempoRestanteSilencio = 0f;
    public bool carretaEnMovimiento = false;

    // Componentes y control interno
    private AudioSource fuenteRadio;
    private AudioSource fuenteCarreta;
    private AudioSource fuenteUI;
    private CrazyCarriageController carriageController;

    private int ultimoIndicePasado = -1;
    private int ultimoIndiceActualidad = -1;
    private float factorFadeActual = 0f;
    private float tiempoReproduccionActual = 0f;
    private bool haciendoFadeSalida = false;
    private bool radioPausadaPorDeshabilitar = false;
    private ModoRadio modoPendienteTrasFade = ModoRadio.Ninguno;
    private bool tieneModoPendiente = false;
    private float timerBusquedaCarreta = 0f;
    private float timerEscaneoBotones = 0f;
    private float ultimoTiempoHoverUI = -1f;

    // =========================================================================
    // INICIALIZACION Y PERSISTENCIA ENTRE ESCENAS
    // =========================================================================

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InicializarFuentesDeAudio();
#if UNITY_EDITOR
            CargarClipsEnEditorSiFaltan();
#endif
        }
        else if (Instance != this)
        {
            Instance.AdoptarClipsSiFaltan(this);
            Destroy(gameObject);
        }
    }

    private void AdoptarClipsSiFaltan(RadioGame otro)
    {
        if (otro == null) return;

        if (cancionPrologo == null && otro.cancionPrologo != null) cancionPrologo = otro.cancionPrologo;
        if ((cancionesPasado == null || cancionesPasado.Count == 0) && otro.cancionesPasado != null && otro.cancionesPasado.Count > 0)
            cancionesPasado = new List<AudioClip>(otro.cancionesPasado);
        if (cancionTitleCard == null && otro.cancionTitleCard != null) cancionTitleCard = otro.cancionTitleCard;
        if ((cancionesActualidad == null || cancionesActualidad.Count == 0) && otro.cancionesActualidad != null && otro.cancionesActualidad.Count > 0)
            cancionesActualidad = new List<AudioClip>(otro.cancionesActualidad);
        if (sonidoCarretaClip == null && otro.sonidoCarretaClip != null) sonidoCarretaClip = otro.sonidoCarretaClip;
        if (sonidoClickUI == null && otro.sonidoClickUI != null) sonidoClickUI = otro.sonidoClickUI;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += AlCargarEscena;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= AlCargarEscena;
    }

    private void Start()
    {
        InicializarFuentesDeAudio();
        AsegurarAudioListenerActivo();
        BuscarControladorDeCarreta();
        ConectarBotonesDeInterfazEnEscena();
        EvaluarEscenaActual(SceneManager.GetActiveScene().name);
    }

    private void InicializarFuentesDeAudio()
    {
        AudioSource[] fuentes = GetComponents<AudioSource>();
        if (fuentes.Length >= 3)
        {
            fuenteRadio = fuentes[0];
            fuenteCarreta = fuentes[1];
            fuenteUI = fuentes[2];
        }
        else
        {
            fuenteRadio = (fuentes.Length >= 1) ? fuentes[0] : gameObject.AddComponent<AudioSource>();
            fuenteCarreta = (fuentes.Length >= 2) ? fuentes[1] : gameObject.AddComponent<AudioSource>();
            fuenteUI = gameObject.AddComponent<AudioSource>();
        }

        ConfigurarFuente2D(fuenteRadio, loop: false, prioridad: 160, ignorePause: true);
        fuenteRadio.volume = 0f;

        ConfigurarFuente2D(fuenteCarreta, loop: true, prioridad: 128, ignorePause: false);
        fuenteCarreta.volume = 0f;

        ConfigurarFuente2D(fuenteUI, loop: false, prioridad: 96, ignorePause: true);
        fuenteUI.volume = 1f;
    }

    private void ConfigurarFuente2D(AudioSource fuente, bool loop, int prioridad, bool ignorePause)
    {
        if (fuente == null) return;
        fuente.enabled = true;
        fuente.mute = false;
        fuente.playOnAwake = false;
        fuente.loop = loop;
        fuente.spatialBlend = 0f;
        fuente.priority = prioridad;
        fuente.ignoreListenerPause = ignorePause;
        fuente.ignoreListenerVolume = false;
        fuente.bypassEffects = false;
        fuente.bypassListenerEffects = false;
        fuente.bypassReverbZones = false;
    }

    private void AsegurarAudioListenerActivo()
    {
        AudioListener.pause = false;

        AudioListener[] listeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude);
        bool hayUnoActivo = false;
        for (int i = 0; i < listeners.Length; i++)
        {
            if (listeners[i] != null && listeners[i].enabled && listeners[i].gameObject.activeInHierarchy)
            {
                if (!hayUnoActivo)
                {
                    hayUnoActivo = true;
                }
                else
                {
                    listeners[i].enabled = false;
                }
            }
        }

        if (!hayUnoActivo)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                AudioListener al = cam.GetComponent<AudioListener>();
                if (al == null) al = cam.gameObject.AddComponent<AudioListener>();
                al.enabled = true;
            }
            else
            {
                AudioListener al = GetComponent<AudioListener>();
                if (al == null) al = gameObject.AddComponent<AudioListener>();
                al.enabled = true;
            }
        }
    }

    private void AlCargarEscena(Scene escena, LoadSceneMode modoCarga)
    {
        InicializarFuentesDeAudio();
        AsegurarAudioListenerActivo();
        BuscarControladorDeCarreta();
        ConectarBotonesDeInterfazEnEscena();
        EvaluarEscenaActual(escena.name);
    }

    private void BuscarControladorDeCarreta()
    {
        carriageController = FindAnyObjectByType<CrazyCarriageController>();
    }

    // =========================================================================
    // DETECCION DE ESCENA Y CAMBIO DE PLAYLIST
    // =========================================================================

    public void EvaluarEscenaActual(string nombreEscena)
    {
        nombreEscenaActual = nombreEscena ?? "";
        ModoRadio modoObjetivo = DeterminarModoPorNombreEscena(nombreEscenaActual);

        if (modoObjetivo == modoActual && !tieneModoPendiente)
        {
            // Si pasamos de Prologo -> Tutorial (ambos usan 'Pasado'), NO cortamos la canción actual.
            return;
        }

        CambiarModoRadio(modoObjetivo);
    }

    private ModoRadio DeterminarModoPorNombreEscena(string nombreEscena)
    {
        string limpio = (nombreEscena ?? "").Trim().ToLowerInvariant();
        string sinEspacios = limpio.Replace(" ", "");

        if (sinEspacios == "prologo")
        {
            return ModoRadio.PrologoSendero;
        }

        if (sinEspacios == "tutorial")
        {
            return ModoRadio.Pasado;
        }

        if (sinEspacios == "titlecard")
        {
            return ModoRadio.TitleCardCueca;
        }

        if (sinEspacios == "talcaactual" || sinEspacios == "presentday")
        {
            return ModoRadio.Actualidad;
        }

        // Respaldo flexible por si se crean variaciones de nombre
        if (limpio.Contains("talca") || limpio.Contains("actual"))
        {
            return ModoRadio.Actualidad;
        }
        if (limpio.Contains("title"))
        {
            return ModoRadio.TitleCardCueca;
        }

        return ModoRadio.Pasado;
    }

    public void CambiarModoRadio(ModoRadio nuevoModo)
    {
        if (fuenteRadio != null && fuenteRadio.isPlaying && factorFadeActual > 0.05f)
        {
            // Hacemos fade-out suave antes de cambiar a la nueva playlist o canción
            haciendoFadeSalida = true;
            modoPendienteTrasFade = nuevoModo;
            tieneModoPendiente = true;
        }
        else
        {
            AplicarNuevoModoInmediato(nuevoModo);
        }
    }

    private void AplicarNuevoModoInmediato(ModoRadio nuevoModo)
    {
        modoActual = nuevoModo;
        haciendoFadeSalida = false;
        tieneModoPendiente = false;
        enPausaDeSilencio = false;
        tiempoRestanteSilencio = 0f;
        tiempoReproduccionActual = 0f;

        if (fuenteRadio != null)
        {
            fuenteRadio.Stop();
            fuenteRadio.clip = null;
        }
        cancionActualNombre = "";

        if (RadioEstaHabilitada() && modoActual != ModoRadio.Ninguno)
        {
            ReproducirSiguienteCancionDelModoActual();
        }
    }

    // =========================================================================
    // BUCLE PRINCIPAL: RADIO ALEATORIA, SILENCIOS Y SONIDO DE CARRETA
    // =========================================================================

    private void Update()
    {
        ActualizarRadio();
        ActualizarSonidoCarreta();

        // Revisar periódicamente por si aparecieron botones nuevos en la UI dinámicamente
        timerEscaneoBotones += Time.unscaledDeltaTime;
        if (timerEscaneoBotones >= 1.0f)
        {
            timerEscaneoBotones = 0f;
            ConectarBotonesDeInterfazEnEscena();
        }
    }

    private bool RadioEstaHabilitada()
    {
        if (GameManager.Instance != null)
        {
            return GameManager.Instance.radioHabilitada;
        }
        return true;
    }

    private bool SonidoCarretaEstaHabilitado()
    {
        if (GameManager.Instance != null)
        {
            return GameManager.Instance.sonidoCarretaHabilitado;
        }
        return true;
    }

    private void ActualizarRadio()
    {
        if (fuenteRadio == null) return;

        bool habilitada = RadioEstaHabilitada() && modoActual != ModoRadio.Ninguno;

        if (!habilitada)
        {
            factorFadeActual = Mathf.MoveTowards(factorFadeActual, 0f, Time.unscaledDeltaTime / Mathf.Max(0.1f, tiempoFadeEntreCanciones));
            fuenteRadio.volume = volumenMusicaRadio * factorFadeActual;

            if (factorFadeActual <= 0.001f && fuenteRadio.isPlaying)
            {
                fuenteRadio.Pause();
                radioPausadaPorDeshabilitar = true;
            }
            return;
        }

        // Si estaba pausada porque fue deshabilitada, reanudamos o lanzamos canción
        if (!fuenteRadio.isPlaying && !enPausaDeSilencio && !haciendoFadeSalida)
        {
            if (radioPausadaPorDeshabilitar && fuenteRadio.clip != null && fuenteRadio.time > 0.05f && fuenteRadio.time < fuenteRadio.clip.length - 0.1f)
            {
                radioPausadaPorDeshabilitar = false;
                fuenteRadio.UnPause();
                if (!fuenteRadio.isPlaying)
                {
                    fuenteRadio.Play();
                }
            }
            else
            {
                radioPausadaPorDeshabilitar = false;
                ReproducirSiguienteCancionDelModoActual();
            }
        }

        // Si estamos esperando un pequeño silencio entre canciones (donde solo suena la carreta)
        if (enPausaDeSilencio)
        {
            tiempoRestanteSilencio -= Time.unscaledDeltaTime;
            if (tiempoRestanteSilencio <= 0f)
            {
                enPausaDeSilencio = false;
                ReproducirSiguienteCancionDelModoActual();
            }
            return;
        }

        // Control de fade-out hacia un cambio de canción o cambio de escena
        if (haciendoFadeSalida)
        {
            factorFadeActual = Mathf.MoveTowards(factorFadeActual, 0f, Time.unscaledDeltaTime / Mathf.Max(0.1f, tiempoFadeEntreCanciones));
            AplicarVolumenRadio();

            if (factorFadeActual <= 0.001f)
            {
                fuenteRadio.Stop();
                haciendoFadeSalida = false;

                if (tieneModoPendiente)
                {
                    AplicarNuevoModoInmediato(modoPendienteTrasFade);
                }
                else
                {
                    IniciarPausaDeSilencioEntreCanciones();
                }
            }
            return;
        }

        // Reproducción normal con fade-in suave
        if (fuenteRadio.isPlaying)
        {
            tiempoReproduccionActual += Time.unscaledDeltaTime;
            factorFadeActual = Mathf.MoveTowards(factorFadeActual, 1f, Time.unscaledDeltaTime / Mathf.Max(0.1f, tiempoFadeEntreCanciones));
            AplicarVolumenRadio();

            // Si se configuró un límite máximo por canción, hace fade-out suave antes de cambiar
            if (duracionMaximaPorCancion > 5f && tiempoReproduccionActual >= duracionMaximaPorCancion)
            {
                haciendoFadeSalida = true;
            }
            // Si falta poco para terminar la canción, empezamos a bajar suavemente el volumen
            else if (fuenteRadio.clip != null && (fuenteRadio.clip.length - fuenteRadio.time) <= tiempoFadeEntreCanciones)
            {
                haciendoFadeSalida = true;
            }
        }
        else
        {
            // La canción terminó por completo -> pequeño momento de silencio y salta a otra canción
            IniciarPausaDeSilencioEntreCanciones();
        }
    }

    private void AplicarVolumenRadio()
    {
        if (fuenteRadio == null) return;

        bool juegoPausado = GameManager.Instance != null &&
                            (GameManager.Instance.juegoDetenidoPorDialogo || GameManager.Instance.juegoPausadoPorEscape);

        float multiplicadorDialogo = juegoPausado ? factorVolumenEnDialogo : 1f;
        fuenteRadio.volume = volumenMusicaRadio * factorFadeActual * multiplicadorDialogo;
    }

    private void IniciarPausaDeSilencioEntreCanciones()
    {
        if (modoActual == ModoRadio.TitleCardCueca || modoActual == ModoRadio.PrologoSendero)
        {
            if (repetirCuecaEnTitleCard || modoActual == ModoRadio.PrologoSendero)
            {
                enPausaDeSilencio = true;
                tiempoRestanteSilencio = 1.5f;
            }
            return;
        }

        float minS = Mathf.Min(tiempoSilencioMinimo, tiempoSilencioMaximo);
        float maxS = Mathf.Max(tiempoSilencioMinimo, tiempoSilencioMaximo);
        enPausaDeSilencio = true;
        tiempoRestanteSilencio = Random.Range(minS, maxS);
        cancionActualNombre = "(Silencio de radio - solo ambiente/carreta)";
    }

    public void ReproducirSiguienteCancionDelModoActual()
    {
        AudioClip siguiente = ElegirClipParaModoActual();
        if (siguiente == null)
        {
            cancionActualNombre = "(Sin canciones asignadas)";
            return;
        }

        fuenteRadio.clip = siguiente;
        fuenteRadio.loop = false;
        fuenteRadio.time = 0f;
        factorFadeActual = 0f;
        tiempoReproduccionActual = 0f;
        haciendoFadeSalida = false;
        fuenteRadio.volume = 0f;
        fuenteRadio.Play();

        cancionActualNombre = siguiente.name;
    }

    private AudioClip ElegirClipParaModoActual()
    {
        switch (modoActual)
        {
            case ModoRadio.PrologoSendero:
                return cancionPrologo != null
                    ? cancionPrologo
                    : ElegirAleatorioSinRepetir(cancionesPasado, ref ultimoIndicePasado);

            case ModoRadio.Pasado:
                return ElegirAleatorioSinRepetir(cancionesPasado, ref ultimoIndicePasado);

            case ModoRadio.TitleCardCueca:
                return cancionTitleCard != null
                    ? cancionTitleCard
                    : ElegirAleatorioSinRepetir(cancionesPasado, ref ultimoIndicePasado);

            case ModoRadio.Actualidad:
                return ElegirAleatorioSinRepetir(cancionesActualidad, ref ultimoIndiceActualidad);

            default:
                return null;
        }
    }

    private AudioClip ElegirAleatorioSinRepetir(List<AudioClip> lista, ref int ultimoIndice)
    {
        if (lista == null || lista.Count == 0) return null;

        // Filtrar nulos por si algún slot quedó vacío
        List<int> indicesValidos = new List<int>();
        for (int i = 0; i < lista.Count; i++)
        {
            if (lista[i] != null) indicesValidos.Add(i);
        }

        if (indicesValidos.Count == 0) return null;
        if (indicesValidos.Count == 1)
        {
            ultimoIndice = indicesValidos[0];
            return lista[ultimoIndice];
        }

        // Evitar repetir exactamente la misma canción dos veces seguidas
        List<int> candidatos = new List<int>();
        foreach (int idx in indicesValidos)
        {
            if (idx != ultimoIndice) candidatos.Add(idx);
        }

        int elegido = candidatos[Random.Range(0, candidatos.Count)];
        ultimoIndice = elegido;
        return lista[elegido];
    }

    // =========================================================================
    // SONIDO DE CARRETA EN MOVIMIENTO (SonidoCarreta.mp3)
    // =========================================================================

    private void ActualizarSonidoCarreta()
    {
        if (fuenteCarreta == null || sonidoCarretaClip == null) return;

        if (carriageController == null)
        {
            timerBusquedaCarreta += Time.unscaledDeltaTime;
            if (timerBusquedaCarreta >= 1.0f)
            {
                timerBusquedaCarreta = 0f;
                BuscarControladorDeCarreta();
            }
        }

        bool juegoPausado = Time.timeScale <= 0.001f ||
                            (GameManager.Instance != null &&
                             (GameManager.Instance.juegoDetenidoPorDialogo || GameManager.Instance.juegoPausadoPorEscape));

        float velocidadActual = 0f;
        if (carriageController != null)
        {
            velocidadActual = Mathf.Abs(carriageController.currentSpeed);
            Rigidbody rbCarreta = carriageController.GetComponent<Rigidbody>();
            if (rbCarreta != null)
            {
                float velocidadRb = new Vector2(rbCarreta.linearVelocity.x, rbCarreta.linearVelocity.z).magnitude;
                velocidadActual = Mathf.Max(velocidadActual, velocidadRb);
            }
        }

        bool debeSonar = SonidoCarretaEstaHabilitado() &&
                         !juegoPausado &&
                         carriageController != null &&
                         velocidadActual > velocidadMinimaParaSonar;

        carretaEnMovimiento = debeSonar;

        float volumenObjetivo = 0f;
        if (debeSonar)
        {
            float tVelocidad = Mathf.InverseLerp(velocidadMinimaParaSonar, Mathf.Max(velocidadMinimaParaSonar + 1f, velocidadParaVolumenMaximo), velocidadActual);
            volumenObjetivo = Mathf.Lerp(volumenMaximoCarreta * 0.65f, volumenMaximoCarreta, tVelocidad);

            if (fuenteCarreta.clip != sonidoCarretaClip)
            {
                fuenteCarreta.clip = sonidoCarretaClip;
            }

            fuenteCarreta.enabled = true;
            fuenteCarreta.mute = false;
            fuenteCarreta.loop = true;

            if (!fuenteCarreta.isPlaying)
            {
                fuenteCarreta.Play();
            }
        }

        fuenteCarreta.volume = Mathf.MoveTowards(fuenteCarreta.volume, volumenObjetivo, suavizadoVolumenCarreta * Time.unscaledDeltaTime);

        if (!debeSonar && fuenteCarreta.volume <= 0.001f && fuenteCarreta.isPlaying)
        {
            fuenteCarreta.Stop();
        }
    }

    // =========================================================================
    // SONIDOS DE INTERFAZ Y BOTONES (HOVER Y CLICK EN TODO EL JUEGO)
    // =========================================================================

    /// <summary>
    /// Recorre todos los botones y controles interactivos de la escena actual para que
    /// suenen automáticamente al pasar el mouse por encima y al presionarlos.
    /// </summary>
    public void ConectarBotonesDeInterfazEnEscena()
    {
        if (!habilitarSonidosBotonesUI) return;

        Selectable[] selectables = FindObjectsByType<Selectable>(FindObjectsInactive.Include);
        for (int i = 0; i < selectables.Length; i++)
        {
            Selectable sel = selectables[i];
            if (sel == null) continue;

            // Excluir Scrollbars para no generar clicks accidentales al arrastrar barras
            if (sel is Scrollbar) continue;

            if (sel.GetComponent<RadioBotonUIListener>() == null)
            {
                sel.gameObject.AddComponent<RadioBotonUIListener>();
            }
        }
    }

    public void ReproducirSonidoHoverUI()
    {
        if (!habilitarSonidosBotonesUI || fuenteUI == null || sonidoClickUI == null) return;
        if (Time.unscaledTime - ultimoTiempoHoverUI < 0.05f) return;

        ultimoTiempoHoverUI = Time.unscaledTime;
        fuenteUI.pitch = 1.08f;
        fuenteUI.PlayOneShot(sonidoClickUI, volumenClickUI * factorVolumenHover);
    }

    public void ReproducirSonidoClickUI()
    {
        if (!habilitarSonidosBotonesUI || fuenteUI == null || sonidoClickUI == null) return;

        fuenteUI.pitch = 1.0f;
        fuenteUI.PlayOneShot(sonidoClickUI, volumenClickUI);
    }

    // =========================================================================
    // AUTO-CARGA EN EDITOR DE LAS CARPETAS PASADO, ACTUALIDAD Y SONIDOS EXTRAS
    // =========================================================================

#if UNITY_EDITOR
    private void OnValidate()
    {
        CargarClipsEnEditorSiFaltan();
    }

    private void CargarClipsEnEditorSiFaltan()
    {
        if (cancionPrologo == null)
        {
            cancionPrologo = BuscarClipPorNombre("Assets/Musica/Pasado", "Sendero");
        }

        if (cancionesPasado == null || cancionesPasado.Count == 0)
        {
            cancionesPasado = CargarClipsDesdeCarpeta("Assets/Musica/Pasado");
        }

        if (cancionesActualidad == null || cancionesActualidad.Count == 0)
        {
            cancionesActualidad = CargarClipsDesdeCarpeta("Assets/Musica/Actualidad");
        }

        if (cancionTitleCard == null)
        {
            cancionTitleCard = BuscarClipPorNombre("Assets/Musica/Pasado", "Cueca Tierra Adentro");
        }

        if (sonidoCarretaClip == null)
        {
            sonidoCarretaClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Musica/Sonidos extras/SonidoCarreta.mp3");
        }

        if (sonidoClickUI == null)
        {
            sonidoClickUI = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Musica/Sonidos extras/ClickGenerico (mp3cut.net).mp3");
        }
    }

    private List<AudioClip> CargarClipsDesdeCarpeta(string rutaCarpeta)
    {
        List<AudioClip> resultado = new List<AudioClip>();
        if (!AssetDatabase.IsValidFolder(rutaCarpeta)) return resultado;

        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { rutaCarpeta });
        foreach (string guid in guids)
        {
            string ruta = AssetDatabase.GUIDToAssetPath(guid);
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ruta);
            if (clip != null) resultado.Add(clip);
        }
        return resultado;
    }

    private AudioClip BuscarClipPorNombre(string rutaCarpeta, string textoEnNombre)
    {
        if (!AssetDatabase.IsValidFolder(rutaCarpeta)) return null;

        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { rutaCarpeta });
        foreach (string guid in guids)
        {
            string ruta = AssetDatabase.GUIDToAssetPath(guid);
            if (ruta.IndexOf(textoEnNombre, System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return AssetDatabase.LoadAssetAtPath<AudioClip>(ruta);
            }
        }
        return null;
    }
#endif
}

/// <summary>
/// Componente ligero que se añade automáticamente a los botones e interfaces del juego
/// para reproducir el sonido de click al pasar el mouse y al presionar.
/// </summary>
public class RadioBotonUIListener : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler
{
    private Selectable selectable;

    private void Awake()
    {
        selectable = GetComponent<Selectable>();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (selectable != null && !selectable.interactable) return;
        if (RadioGame.Instance != null)
        {
            RadioGame.Instance.ReproducirSonidoHoverUI();
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (selectable != null && !selectable.interactable) return;
        if (RadioGame.Instance != null)
        {
            RadioGame.Instance.ReproducirSonidoClickUI();
        }
    }
}
