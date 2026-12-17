using UnityEngine;

/// <summary>
/// Controla el indicador 3D de Fases Lunares dentro de CanvasMinmap:
/// centra, orienta y escala el modelo "Marco de fases lunares" en la parte superior
/// de la pantalla (en línea con los medidores de tiempo) y muestra al centro del marco
/// el modelo 3D correspondiente en español a la fase lunar actual:
/// Luna Nueva, Cuarto Creciente, Luna Llena y Cuarto Menguante.
/// </summary>
[ExecuteAlways]
public class IndicadorFaseLunarHUD : MonoBehaviour
{
    [Header("1. Referencias del Marco y Modelos 3D de Fases (en Español)")]
    [Tooltip("Pivote del modelo 3D MarcoDeFasesLunares")]
    public Transform marcoFasesLunaresPivot;

    [Tooltip("Pivote del modelo 3D Luna Nueva")]
    public Transform lunaNuevaPivot;

    [Tooltip("Pivote del modelo 3D Cuarto Creciente (CuartCresiente)")]
    public Transform cuartoCrecientePivot;

    [Tooltip("Pivote del modelo 3D Luna Llena")]
    public Transform lunaLlenaPivot;

    [Tooltip("Pivote del modelo 3D Cuarto Menguante")]
    public Transform cuartoMenguantePivot;

    [Header("2. Tamaño y Profundidad dentro de CanvasMinmap")]
    [Tooltip("Ancho deseado del marco de fases lunares en unidades del Canvas")]
    [Min(40f)]
    public float anchoMarcoEnCanvas = 225f;

    [Tooltip("Tamaño relativo del disco lunar dentro del centro del marco (ej. 0.46 = 46% del ancho total del marco)")]
    [Range(0.20f, 0.75f)]
    public float proporcionLunaDentroDelMarco = 0.46f;

    [Tooltip("Profundidad Z local del marco frente al plano del Canvas (negativo = más cerca de UI_Camera)")]
    public float profundidadZMarco = -15f;

    [Tooltip("Profundidad Z local de la luna activa frente al fondo del marco (más negativo = por delante del fondo)")]
    public float profundidadZLuna = -38f;

    [Tooltip("Voltea 180° en Y los iconos de las fases lunares (desactivado para mostrar la cara frontal con cráteres y brillo en lugar de la tapa trasera blanca)")]
    public bool invertirCaraLunas = false;

    [Tooltip("Rotación Z extra en grados para los 4 iconos de fases lunares (180 para voltearlos derecho manteniendo su cara frontal hacia la cámara)")]
    public float rotacionExtraZIconos = 180f;

    [Header("3. Referencias del Sistema (Auto-detectadas)")]
    public SistemaFasesLunares sistemaFasesLunares;
    public Camera camaraUI3D;

    [Header("4. Estado Actual (Solo Lectura)")]
    public MoonPhase faseMostradaActual = (MoonPhase)(-1);

    private bool modelosAlineados = false;

    private void Awake()
    {
        AutoDetectarReferencias();
        ConfigurarCapasYCamaraUI();
    }

    private void OnEnable()
    {
        AutoDetectarReferencias();
        ConfigurarCapasYCamaraUI();
        modelosAlineados = false;
        AlinearYCentrarTodosLosModelos();
        ActualizarFaseLunarVisual(forzar: true);
    }

    private void Start()
    {
        AutoDetectarReferencias();
        ConfigurarCapasYCamaraUI();
        if (!modelosAlineados)
        {
            AlinearYCentrarTodosLosModelos();
        }
        ActualizarFaseLunarVisual(forzar: true);
    }

    private void OnValidate()
    {
        modelosAlineados = false;
    }

    private void Update()
    {
        if (!modelosAlineados)
        {
            AlinearYCentrarTodosLosModelos();
        }

        ActualizarFaseLunarVisual(forzar: false);
    }

    private void AutoDetectarReferencias()
    {
        if (marcoFasesLunaresPivot == null) marcoFasesLunaresPivot = transform.Find("Marco_FasesLunares_Pivot");
        if (lunaNuevaPivot == null) lunaNuevaPivot = transform.Find("LunaNueva_Pivot");
        if (cuartoCrecientePivot == null) cuartoCrecientePivot = transform.Find("CuartoCreciente_Pivot");
        if (lunaLlenaPivot == null) lunaLlenaPivot = transform.Find("LunaLlena_Pivot");
        if (cuartoMenguantePivot == null) cuartoMenguantePivot = transform.Find("CuartoMenguante_Pivot");

        if (sistemaFasesLunares == null)
        {
            sistemaFasesLunares = SistemaFasesLunares.InstanciaActiva != null
                ? SistemaFasesLunares.InstanciaActiva
                : FindAnyObjectByType<SistemaFasesLunares>();
        }

        if (camaraUI3D == null)
        {
            Canvas canvasPadre = GetComponentInParent<Canvas>();
            if (canvasPadre != null && canvasPadre.worldCamera != null)
            {
                camaraUI3D = canvasPadre.worldCamera;
            }
        }
    }

    private void ConfigurarCapasYCamaraUI()
    {
        AsignarCapaRecursiva(gameObject, 5);

        if (camaraUI3D != null)
        {
            camaraUI3D.enabled = true;
            camaraUI3D.cullingMask = (1 << 5);
        }
    }

    /// <summary>
    /// Orienta, centra exactamente en (0, 0) y escala tanto el Marco de Fases Lunares
    /// como los 4 modelos 3D de las fases en español para que queden al centro del marco.
    /// </summary>
    [ContextMenu("Auto-Alinear y Centrar Marco y Fases 3D")]
    public void AlinearYCentrarTodosLosModelos()
    {
        AutoDetectarReferencias();
        ConfigurarCapasYCamaraUI();

        if (marcoFasesLunaresPivot != null)
        {
            AlinearYCentrarModeloMarco(marcoFasesLunaresPivot, anchoMarcoEnCanvas, profundidadZMarco);
        }

        float tamanoObjetivoLuna = anchoMarcoEnCanvas * proporcionLunaDentroDelMarco;

        if (lunaNuevaPivot != null) AlinearYCentrarModeloLuna(lunaNuevaPivot, tamanoObjetivoLuna, profundidadZLuna);
        if (cuartoCrecientePivot != null) AlinearYCentrarModeloLuna(cuartoCrecientePivot, tamanoObjetivoLuna, profundidadZLuna);
        if (lunaLlenaPivot != null) AlinearYCentrarModeloLuna(lunaLlenaPivot, tamanoObjetivoLuna, profundidadZLuna);
        if (cuartoMenguantePivot != null) AlinearYCentrarModeloLuna(cuartoMenguantePivot, tamanoObjetivoLuna, profundidadZLuna);

        modelosAlineados = true;
    }

    /// <summary>
    /// Actualiza de inmediato el icono 3D mostrado dentro del marco para una fase lunar específica.
    /// </summary>
    public void EstablecerFase(MoonPhase faseObjetivo)
    {
        AutoDetectarReferencias();
        faseMostradaActual = faseObjetivo;

        if (lunaNuevaPivot != null) lunaNuevaPivot.gameObject.SetActive(faseObjetivo == MoonPhase.New);
        if (cuartoCrecientePivot != null) cuartoCrecientePivot.gameObject.SetActive(faseObjetivo == MoonPhase.Waxing);
        if (lunaLlenaPivot != null) lunaLlenaPivot.gameObject.SetActive(faseObjetivo == MoonPhase.Full);
        if (cuartoMenguantePivot != null) cuartoMenguantePivot.gameObject.SetActive(faseObjetivo == MoonPhase.Third);
    }

    private void ActualizarFaseLunarVisual(bool forzar)
    {
        MoonPhase faseObjetivo = ObtenerFaseActual();
        if (!forzar && faseObjetivo == faseMostradaActual) return;

        EstablecerFase(faseObjetivo);
    }

    private MoonPhase ObtenerFaseActual()
    {
        if (sistemaFasesLunares != null)
        {
            return sistemaFasesLunares.faseActual;
        }

        if (GameManager.Instance != null)
        {
            return GameManager.Instance.currentMoonPhase;
        }

        return MoonPhase.New;
    }

    private void AlinearYCentrarModeloMarco(Transform pivote, float anchoObjetivo, float profundidadZ)
    {
        if (pivote == null || pivote.childCount == 0) return;

        Transform hijo = pivote.GetChild(0);
        pivote.localRotation = Quaternion.identity;
        pivote.localScale = Vector3.one;
        hijo.localPosition = Vector3.zero;

        // En MarcoDeFasesLunares.fbx las estrellas frontales están en +X -> con Y=-90° miran hacia -Z (UI_Camera)
        Quaternion[] candidatas =
        {
            Quaternion.Euler(0f, -90f, 0f),
            Quaternion.Euler(0f, 90f, 0f),
            Quaternion.Euler(0f, 0f, 0f),
            Quaternion.Euler(-90f, 0f, 0f)
        };

        Quaternion mejor = candidatas[0];
        float mejorPuntaje = float.MinValue;

        foreach (Quaternion rot in candidatas)
        {
            hijo.localRotation = rot;
            if (!CalcularBoundsLocales(pivote, pivote, out Bounds b)) continue;

            float puntaje = (b.size.x * 2.0f) + b.size.y - (b.size.z * 2.5f);
            if (Mathf.Approximately(rot.eulerAngles.y, 270f))
            {
                puntaje += 0.25f;
            }

            if (puntaje > mejorPuntaje)
            {
                mejorPuntaje = puntaje;
                mejor = rot;
            }
        }

        hijo.localRotation = mejor;

        if (CalcularBoundsLocales(pivote, pivote, out Bounds boundsFinal))
        {
            float anchoActual = Mathf.Max(0.001f, boundsFinal.size.x);
            float escala = anchoObjetivo / anchoActual;
            pivote.localScale = Vector3.one * escala;

            // Elimina el desfase de origen del FBX para centrar exactamente el marco dentro del RectTransform
            Vector2 centroPanel = ObtenerCentroLocalPanel();
            hijo.localPosition -= boundsFinal.center;
            pivote.localPosition = new Vector3(centroPanel.x, centroPanel.y, profundidadZ);
        }
    }

    private void AlinearYCentrarModeloLuna(Transform pivote, float diametroObjetivo, float profundidadZ)
    {
        if (pivote == null || pivote.childCount == 0) return;

        Transform hijo = pivote.GetChild(0);
        pivote.localRotation = Quaternion.identity;
        pivote.localScale = Vector3.one;
        hijo.localPosition = Vector3.zero;

        // Igual que MarcoDeFasesLunares o volteado 180° en Y según invertirCaraLunas, manteniendo el marco fijo
        float anguloYPreferido = invertirCaraLunas ? 90f : -90f;
        Quaternion[] candidatas =
        {
            Quaternion.Euler(0f, -90f, 0f),
            Quaternion.Euler(0f, 90f, 0f),
            Quaternion.Euler(-90f, 0f, 0f),
            Quaternion.Euler(90f, 0f, 0f),
            Quaternion.Euler(0f, 0f, 0f)
        };

        Quaternion mejor = candidatas[0];
        float mejorPuntaje = float.MinValue;

        foreach (Quaternion rot in candidatas)
        {
            hijo.localRotation = rot;
            if (!CalcularBoundsLocales(pivote, pivote, out Bounds b)) continue;

            float puntaje = b.size.x + b.size.y - (b.size.z * 6.0f);
            float difY = Mathf.Abs(Mathf.DeltaAngle(rot.eulerAngles.y, anguloYPreferido));
            if (Mathf.Abs(Mathf.DeltaAngle(rot.eulerAngles.x, 0f)) < 1f && difY < 1f)
            {
                puntaje += 0.5f;
            }

            if (puntaje > mejorPuntaje)
            {
                mejorPuntaje = puntaje;
                mejor = rot;
            }
        }

        if (!Mathf.Approximately(rotacionExtraZIconos, 0f))
        {
            mejor = Quaternion.Euler(0f, 0f, rotacionExtraZIconos) * mejor;
        }

        hijo.localRotation = mejor;

        if (CalcularBoundsLocales(pivote, pivote, out Bounds boundsFinal))
        {
            float dimensionMayor = Mathf.Max(0.001f, Mathf.Max(boundsFinal.size.x, boundsFinal.size.y));
            float escala = diametroObjetivo / dimensionMayor;
            pivote.localScale = Vector3.one * escala;

            // Centra cada fase lunar exactamente en el centro del marco anulando los desfases del FBX
            Vector2 centroPanel = ObtenerCentroLocalPanel();
            hijo.localPosition -= boundsFinal.center;
            pivote.localPosition = new Vector3(centroPanel.x, centroPanel.y, profundidadZ);
        }
    }

    private Vector2 ObtenerCentroLocalPanel()
    {
        RectTransform rt = transform as RectTransform;
        return rt != null ? rt.rect.center : Vector2.zero;
    }

    private static bool CalcularBoundsLocales(Transform raiz, Transform espacioLocal, out Bounds resultado)
    {
        resultado = default;
        bool tiene = false;

        MeshFilter[] filtros = raiz.GetComponentsInChildren<MeshFilter>(true);
        foreach (MeshFilter mf in filtros)
        {
            if (mf == null || mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Vector3 c = mb.center;
            Vector3 e = mb.extents;

            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 esquinaLocalMalla = c + new Vector3(e.x * sx, e.y * sy, e.z * sz);
                Vector3 esquinaMundo = mf.transform.TransformPoint(esquinaLocalMalla);
                Vector3 esquinaEnEspacio = espacioLocal.InverseTransformPoint(esquinaMundo);

                if (!tiene)
                {
                    resultado = new Bounds(esquinaEnEspacio, Vector3.zero);
                    tiene = true;
                }
                else
                {
                    resultado.Encapsulate(esquinaEnEspacio);
                }
            }
        }

        return tiene;
    }

    private static void AsignarCapaRecursiva(GameObject obj, int capa)
    {
        if (obj == null) return;
        obj.layer = capa;
        foreach (Transform hijo in obj.transform)
        {
            AsignarCapaRecursiva(hijo.gameObject, capa);
        }
    }
}
