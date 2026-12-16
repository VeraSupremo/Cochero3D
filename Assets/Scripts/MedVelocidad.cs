using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Script para el Medidor de Velocidad visual de 3 Fases (Verde -> Amarillo -> Rojo MAX).
/// Soporta dos modos:
/// - Modo 3D en UI (Canvas en Screen Space - Camera con UI_Camera): coloca y anima los modelos 3D
///   de la espuela (Velocimetro.fbx) y la varilla con cabeza de caballo (varilla.fbx) directamente dentro de Plano_FondoBarra.
/// - Modo 2D (legado): mueve 2 UI Images dentro del Canvas.
/// </summary>
[ExecuteAlways]
public class MedVelocidad : MonoBehaviour
{
    public enum ModoCalculoVelocidad
    {
        PorEstadosDeFase,     // Se posiciona según las 3 etapas (Lento = Verde, Medio = Amarillo, GalopeRapido = Rojo MAX)
        PorVelocidadContinua  // Se desliza continuamente según la velocidad actual (0 a fastSpeed)
    }

    // =========================================================================
    // 1. REFERENCIA AL PROTAGONISTA (AUTO-DETECTADA)
    // =========================================================================

    [Header("1. Referencia al Protagonista (Caballos)")]
    [Tooltip("Arrastra aquí el objeto Caballos. Si lo dejas vacío, el script lo busca automáticamente al dar Play.")]
    public CrazyCarriageController protagonistaController;

    [Tooltip("Elige si la varilla se mueve por los Estados de Fase (Verde/Amarillo/Rojo MAX) o por la Velocidad Continua")]
    public ModoCalculoVelocidad modoDeFuncionamiento = ModoCalculoVelocidad.PorEstadosDeFase;

    // =========================================================================
    // 2. MODO 3D EN UI (ESPUELA + VARILLA DENTRO DE PLANO_FONDOBARRA)
    // =========================================================================

    [Header("2. Modelos 3D dentro de la UI (Plano_FondoBarra)")]
    [Tooltip("Si está activo, usa los modelos 3D (espuela y varilla) directamente dentro del Canvas Screen Space - Camera")]
    public bool usarModelos3D = true;

    [Tooltip("Pivote de la espuela 3D (hijo de Plano_FondoBarra)")]
    public Transform modeloVelocimetro3D;

    [Tooltip("Pivote de la varilla 3D con cabeza de caballo (hijo de Plano_FondoBarra)")]
    public Transform modeloVarilla3D;

    [Tooltip("Cámara dedicada para la UI (UI_Camera) que renderiza únicamente la capa UI (5)")]
    public Camera camaraUI3D;

    [Tooltip("Ajusta automáticamente rotación, centro y escala de los modelos 3D al tamaño de la interfaz")]
    public bool autoAlinearYEscalarAlIniciar = true;

    [Tooltip("Ancho deseado en unidades del Canvas para la espuela 3D (ej. 300 dentro de 340x240)")]
    public float anchoObjetivoEspuelaEnCanvas = 300f;

    [Tooltip("Profundidad Z local dentro del Canvas para la espuela (negativo = delante del plano UI)")]
    public float profundidadZSpurEnCanvas = -25f;

    [Tooltip("Profundidad Z local dentro del Canvas para la varilla (más negativo = por delante de la espuela)")]
    public float profundidadZVarillaEnCanvas = -55f;

    // =========================================================================
    // 3. ANGULOS Y SUAVIZADO DE LA VARILLA 3D SOBRE LA ESPUELA
    // =========================================================================

    [Header("3. Ángulos y Suavizado de la Varilla 3D")]
    [Tooltip("Eje local alrededor del cual gira la varilla 3D (por defecto Z: 0, 0, 1)")]
    public Vector3 ejeRotacionVarilla3D = Vector3.forward;

    [Tooltip("Rotación base adicional del pivote de la varilla 3D")]
    public Vector3 rotacionBaseVarilla3D = Vector3.zero;

    [Tooltip("Ángulo cuando está Detenido (extremo izquierdo / inicio Verde de la espuela)")]
    public float angulo3DDetenido = 68f;

    [Tooltip("Ángulo en Fase 1 (Lento / zona Verde)")]
    public float angulo3DFase1Verde = 30f;

    [Tooltip("Ángulo en Fase 2 (Medio / zona Amarilla central)")]
    public float angulo3DFase2Amarillo = 0f;

    [Tooltip("Ángulo en Fase 3 (Galope Rápido / zona Roja MAX)")]
    public float angulo3DFase3RojoMax = -68f;

    [Tooltip("Qué tan rápido y suave se mueve la varilla de una fase a otra")]
    public float velocidadSuavizadoVarilla = 7f;

    // =========================================================================
    // 4. MODO 2D LEGADO (SI NO SE USAN MODELOS 3D)
    // =========================================================================

    [Header("4. Modo 2D Legado (Solo si desactivas usarModelos3D)")]
    public RectTransform planoFondoBarra;
    public RectTransform planoVarillaIndicadora;
    public Sprite fotoBarraTresFases;
    public Sprite fotoVarillaIndicadora;
    public float posXDetenido = -115f;
    public float posXFase1Verde = -65f;
    public float posXFase2Amarillo = 10f;
    public float posXFase3RojoMax = 95f;
    public float posYBaseVarilla = 0f;
    public bool seguirCurvaDeLaBarra = true;
    public float alturaExtraEnCentroCurva = 14f;
    public float anguloIzquierdaVerde = 16f;
    public float anguloDerechaRojoMax = -16f;

    // =========================================================================
    // ESTADO EN TIEMPO REAL (SOLO LECTURA)
    // =========================================================================

    [Header("Estado Actual del Medidor (Solo Lectura)")]
    [Range(0f, 1f)] public float porcentajeActualMedidor = 0f;
    public CrazyCarriageController.MovementStage faseActualProtagonista;

    private float posXActual;
    private float anguloActual3D;

    private void Awake()
    {
        AutoDetectarReferencias();
        ConfigurarCanvasYCamarasPara3D();
    }

    private void OnEnable()
    {
        AutoDetectarReferencias();
        ConfigurarCanvasYCamarasPara3D();
    }

    private void Start()
    {
        AutoDetectarReferencias();
        ConfigurarCanvasYCamarasPara3D();

        if (!Application.isPlaying) return;

        AutoDetectarProtagonista();
        posXActual = posXDetenido;
        anguloActual3D = angulo3DDetenido;

        if (usarModelos3D && autoAlinearYEscalarAlIniciar)
        {
            AutoAlinearYEscalarModelos3DEnUI();
        }

        ActualizarPosicionYRotacionDeVarilla(true);
    }

    private void AutoDetectarReferencias()
    {
        if (planoFondoBarra == null)
        {
            planoFondoBarra = GetComponent<RectTransform>();
        }

        if (usarModelos3D)
        {
            if (modeloVelocimetro3D == null)
            {
                Transform t = transform.Find("Velocimetro_Espuela_Pivot");
                if (t != null) modeloVelocimetro3D = t;
            }
            if (modeloVarilla3D == null)
            {
                Transform t = transform.Find("Varilla_Caballo_Pivot");
                if (t != null) modeloVarilla3D = t;
            }
        }
        else if (planoVarillaIndicadora == null && transform.childCount > 0)
        {
            planoVarillaIndicadora = transform.GetChild(0).GetComponent<RectTransform>();
        }

        if (camaraUI3D == null)
        {
            Canvas canvasPadre = GetComponentInParent<Canvas>();
            if (canvasPadre != null && canvasPadre.worldCamera != null)
            {
                camaraUI3D = canvasPadre.worldCamera;
            }
            else
            {
                GameObject objCam = GameObject.Find("UI_Camera");
                if (objCam != null) camaraUI3D = objCam.GetComponent<Camera>();
            }
        }
    }

    /// <summary>
    /// Configura el Canvas padre en Screen Space - Camera apuntando a UI_Camera,
    /// asigna la capa UI (5) a los modelos 3D y evita que las cámaras del mapa los dibujen.
    /// </summary>
    private void ConfigurarCanvasYCamarasPara3D()
    {
        if (!usarModelos3D) return;

        if (modeloVelocimetro3D != null) AsignarCapaRecursiva(modeloVelocimetro3D.gameObject, 5);
        if (modeloVarilla3D != null) AsignarCapaRecursiva(modeloVarilla3D.gameObject, 5);

        // Quitar Image o RawImage accidental del contenedor para que nunca salga un rectángulo blanco
        if (Application.isPlaying)
        {
            RawImage raw = GetComponent<RawImage>();
            if (raw != null) raw.enabled = false;
            Image img = GetComponent<Image>();
            if (img != null) img.enabled = false;
        }

        Canvas canvasPadre = GetComponentInParent<Canvas>();
        if (canvasPadre != null && camaraUI3D != null)
        {
            if (canvasPadre.renderMode != RenderMode.ScreenSpaceCamera)
            {
                canvasPadre.renderMode = RenderMode.ScreenSpaceCamera;
            }
            if (canvasPadre.worldCamera != camaraUI3D)
            {
                canvasPadre.worldCamera = camaraUI3D;
            }
        }

        if (camaraUI3D != null)
        {
            camaraUI3D.enabled = true;
            camaraUI3D.cullingMask = (1 << 5);
            camaraUI3D.clearFlags = CameraClearFlags.Depth;
        }

        Camera[] todasLasCamaras = FindObjectsByType<Camera>(FindObjectsInactive.Include);
        foreach (Camera cam in todasLasCamaras)
        {
            if (cam != null && cam != camaraUI3D)
            {
                cam.cullingMask &= ~(1 << 5);
            }
        }
    }

    private void AsignarCapaRecursiva(GameObject obj, int capa)
    {
        if (obj == null) return;
        obj.layer = capa;
        foreach (Transform hijo in obj.transform)
        {
            AsignarCapaRecursiva(hijo.gameObject, capa);
        }
    }

    /// <summary>
    /// Orienta, centra en su pivote y escala automáticamente tanto la espuela (Velocimetro.fbx)
    /// como la varilla con cabeza de caballo (varilla.fbx) dentro del RectTransform de Plano_FondoBarra.
    /// </summary>
    [ContextMenu("Auto-Alinear Modelos 3D en UI")]
    public void AutoAlinearYEscalarModelos3DEnUI()
    {
        AutoDetectarReferencias();
        if (planoFondoBarra == null || modeloVelocimetro3D == null) return;

        Transform hijoEspuela = (modeloVelocimetro3D.childCount > 0) ? modeloVelocimetro3D.GetChild(0) : null;
        if (hijoEspuela != null)
        {
            AlinearHijoEspuela(modeloVelocimetro3D, hijoEspuela);
        }

        if (CalcularBoundsLocales(modeloVelocimetro3D, modeloVelocimetro3D, out Bounds boundsEspuela))
        {
            float anchoActual = Mathf.Max(0.001f, boundsEspuela.size.x);
            float factorEscala = anchoObjetivoEspuelaEnCanvas / anchoActual;
            modeloVelocimetro3D.localScale = Vector3.one * factorEscala;

            if (hijoEspuela != null)
            {
                // Centrar el tornillo inferior de la espuela en (0, 0, 0) del pivote
                float centroX = boundsEspuela.center.x;
                float pivoteY = boundsEspuela.min.y + (boundsEspuela.size.y * 0.14f);
                float centroZ = boundsEspuela.center.z;
                hijoEspuela.localPosition -= new Vector3(centroX, pivoteY, centroZ);
            }

            float posYEnPanel = -anchoObjetivoEspuelaEnCanvas * 0.20f;
            modeloVelocimetro3D.localPosition = new Vector3(0f, posYEnPanel, profundidadZSpurEnCanvas);
        }

        if (modeloVarilla3D != null)
        {
            Transform hijoVarilla = (modeloVarilla3D.childCount > 0) ? modeloVarilla3D.GetChild(0) : null;
            if (hijoVarilla != null)
            {
                AlinearHijoVarilla(modeloVarilla3D, hijoVarilla);
            }

            if (CalcularBoundsLocales(modeloVarilla3D, modeloVarilla3D, out Bounds boundsVarilla))
            {
                float altoActual = Mathf.Max(0.001f, boundsVarilla.size.y);
                float altoObjetivoVarilla = anchoObjetivoEspuelaEnCanvas * 0.38f;
                float factorVarilla = altoObjetivoVarilla / altoActual;
                modeloVarilla3D.localScale = Vector3.one * factorVarilla;

                if (hijoVarilla != null)
                {
                    // Colocar la base inferior de la varilla justo en (0, 0, 0) para que rote sobre la tuerca de la espuela
                    float centroX = boundsVarilla.center.x;
                    float pivoteY = boundsVarilla.min.y + (boundsVarilla.size.y * 0.05f);
                    float centroZ = boundsVarilla.center.z;
                    hijoVarilla.localPosition -= new Vector3(centroX, pivoteY, centroZ);
                }

                modeloVarilla3D.localPosition = new Vector3(
                    modeloVelocimetro3D.localPosition.x,
                    modeloVelocimetro3D.localPosition.y,
                    profundidadZVarillaEnCanvas
                );
            }
        }
    }

    private void AlinearHijoEspuela(Transform pivote, Transform hijo)
    {
        pivote.localRotation = Quaternion.identity;
        pivote.localScale = Vector3.one;
        hijo.localPosition = Vector3.zero;

        Quaternion[] candidatas = new Quaternion[]
        {
            Quaternion.Euler(0f, 0f, 0f),
            Quaternion.Euler(0f, 90f, 0f),
            Quaternion.Euler(0f, -90f, 0f),
            Quaternion.Euler(0f, 180f, 0f),
            Quaternion.Euler(-90f, 0f, 0f),
            Quaternion.Euler(90f, 0f, 0f)
        };

        Quaternion mejor = candidatas[0];
        float mejorPuntaje = float.MinValue;

        foreach (Quaternion rot in candidatas)
        {
            hijo.localRotation = rot;
            if (!CalcularBoundsLocales(pivote, pivote, out Bounds b)) continue;

            // Buscamos ancho horizontal (X) máximo, buena altura (Y), y mínimo grosor (Z)
            float puntaje = (b.size.x * 2.0f) + b.size.y - (b.size.z * 2.5f);

            // Verificar materiales Green (debe quedar a la izquierda) y Red (a la derecha) y delante (-Z)
            bool tieneVerde = TryObtenerCentroSubmallaPorMaterial(pivote, pivote, "Green", out Vector3 centroVerde);
            bool tieneRojo = TryObtenerCentroSubmallaPorMaterial(pivote, pivote, "Red", out Vector3 centroRojo);
            bool tieneAmarillo = TryObtenerCentroSubmallaPorMaterial(pivote, pivote, "Yellow", out Vector3 centroAmarillo);

            if (tieneVerde && tieneRojo)
            {
                if (centroVerde.x < centroRojo.x) puntaje += 500f;
                else puntaje -= 500f;

                // Los colores deben quedar mirando hacia la cámara (-Z), no hacia atrás (+Z)
                float promedioZColores = (centroVerde.z + centroRojo.z) * 0.5f;
                if (promedioZColores <= b.center.z + 0.01f) puntaje += 250f;
                else puntaje -= 250f;
            }

            if (tieneAmarillo && tieneVerde)
            {
                if (centroAmarillo.y > centroVerde.y) puntaje += 300f;
                else puntaje -= 300f;
            }

            if (puntaje > mejorPuntaje)
            {
                mejorPuntaje = puntaje;
                mejor = rot;
            }
        }

        // Si las mallas no son legibles para leer sub-materiales Green/Red, elegir Y=+90 cuando el ancho quede en X
        if (Mathf.Approximately(mejor.eulerAngles.y, 270f) &&
            !TryObtenerCentroSubmallaPorMaterial(pivote, pivote, "Green", out _))
        {
            Quaternion rotMas90 = Quaternion.Euler(0f, 90f, 0f);
            hijo.localRotation = rotMas90;
            if (CalcularBoundsLocales(pivote, pivote, out Bounds b90) && b90.size.x > b90.size.z * 1.4f)
            {
                mejor = rotMas90;
            }
        }

        hijo.localRotation = mejor;
    }

    private void AlinearHijoVarilla(Transform pivote, Transform hijo)
    {
        pivote.localRotation = Quaternion.identity;
        pivote.localScale = Vector3.one;
        hijo.localPosition = Vector3.zero;

        Quaternion[] candidatas = new Quaternion[]
        {
            Quaternion.Euler(0f, 0f, 0f),
            Quaternion.Euler(0f, 90f, 0f),
            Quaternion.Euler(0f, -90f, 0f),
            Quaternion.Euler(0f, 180f, 0f),
            Quaternion.Euler(0f, 0f, 90f),
            Quaternion.Euler(0f, 0f, -90f)
        };

        Quaternion mejor = candidatas[0];
        float mejorPuntaje = float.MinValue;

        foreach (Quaternion rot in candidatas)
        {
            hijo.localRotation = rot;
            if (!CalcularBoundsLocales(pivote, pivote, out Bounds b)) continue;

            // La varilla debe quedar alta en Y, visible de frente en X, y muy delgada en profundidad Z
            float puntaje = (b.size.y * 2.5f) + b.size.x - (b.size.z * 5.0f);
            if (puntaje > mejorPuntaje)
            {
                mejorPuntaje = puntaje;
                mejor = rot;
            }
        }

        // Si las mallas no son legibles para leer sub-materiales Green/Red, elegir Y=+90 cuando el ancho quede en X
        if (Mathf.Approximately(mejor.eulerAngles.y, 270f) &&
            !TryObtenerCentroSubmallaPorMaterial(pivote, pivote, "Green", out _))
        {
            Quaternion rotMas90 = Quaternion.Euler(0f, 90f, 0f);
            hijo.localRotation = rotMas90;
            if (CalcularBoundsLocales(pivote, pivote, out Bounds b90) && b90.size.x > b90.size.z * 1.4f)
            {
                mejor = rotMas90;
            }
        }

        hijo.localRotation = mejor;
    }

    private bool CalcularBoundsLocales(Transform raiz, Transform espacioLocal, out Bounds resultado)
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
                Vector3 esquinaEspacio = espacioLocal.InverseTransformPoint(esquinaMundo);

                if (!tiene)
                {
                    resultado = new Bounds(esquinaEspacio, Vector3.zero);
                    tiene = true;
                }
                else
                {
                    resultado.Encapsulate(esquinaEspacio);
                }
            }
        }

        return tiene;
    }

    private bool TryObtenerCentroSubmallaPorMaterial(Transform raiz, Transform espacioLocal, string textoMaterial, out Vector3 centro)
    {
        centro = Vector3.zero;
        int contador = 0;
        Vector3 suma = Vector3.zero;

        MeshFilter[] filtros = raiz.GetComponentsInChildren<MeshFilter>(true);
        foreach (MeshFilter mf in filtros)
        {
            if (mf == null || mf.sharedMesh == null) continue;
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr == null) continue;

            Material[] mats = mr.sharedMaterials;
            Mesh mesh = mf.sharedMesh;
            if (!mesh.isReadable) continue;
            Vector3[] verts = mesh.vertices;

            for (int sub = 0; sub < mesh.subMeshCount && sub < mats.Length; sub++)
            {
                if (mats[sub] == null) continue;
                if (mats[sub].name.IndexOf(textoMaterial, System.StringComparison.OrdinalIgnoreCase) < 0) continue;

                int[] tris = mesh.GetTriangles(sub);
                for (int i = 0; i < tris.Length; i++)
                {
                    Vector3 mundo = mf.transform.TransformPoint(verts[tris[i]]);
                    suma += espacioLocal.InverseTransformPoint(mundo);
                    contador++;
                }
            }
        }

        if (contador > 0)
        {
            centro = suma / contador;
            return true;
        }
        return false;
    }

    private void Update()
    {
        if (!Application.isPlaying) return;

        if (protagonistaController == null)
        {
            AutoDetectarProtagonista();
            if (protagonistaController == null) return;
        }

        if (!usarModelos3D && planoVarillaIndicadora == null) return;
        if (usarModelos3D && modeloVarilla3D == null) return;

        ActualizarPosicionYRotacionDeVarilla(false);
    }

    private void AutoDetectarProtagonista()
    {
        if (protagonistaController == null)
        {
            protagonistaController = FindAnyObjectByType<CrazyCarriageController>();
        }
    }

    private void ActualizarPosicionYRotacionDeVarilla(bool instantaneo)
    {
        faseActualProtagonista = protagonistaController.currentStage;

        if (usarModelos3D && modeloVarilla3D != null)
        {
            ActualizarVarilla3D(instantaneo);
            return;
        }

        if (planoVarillaIndicadora == null) return;

        float posXObjetivo = posXDetenido;
        if (modoDeFuncionamiento == ModoCalculoVelocidad.PorEstadosDeFase)
        {
            switch (faseActualProtagonista)
            {
                case CrazyCarriageController.MovementStage.Detenido: posXObjetivo = posXDetenido; break;
                case CrazyCarriageController.MovementStage.Lento: posXObjetivo = posXFase1Verde; break;
                case CrazyCarriageController.MovementStage.Medio: posXObjetivo = posXFase2Amarillo; break;
                case CrazyCarriageController.MovementStage.GalopeRapido: posXObjetivo = posXFase3RojoMax; break;
            }
        }
        else
        {
            float velMax = Mathf.Max(1f, protagonistaController.fastSpeed);
            float tVelocidad = Mathf.Clamp01(protagonistaController.currentSpeed / velMax);
            posXObjetivo = Mathf.Lerp(posXDetenido, posXFase3RojoMax, tVelocidad);
        }

        posXActual = instantaneo
            ? posXObjetivo
            : Mathf.Lerp(posXActual, posXObjetivo, velocidadSuavizadoVarilla * Time.deltaTime);

        porcentajeActualMedidor = Mathf.InverseLerp(posXDetenido, posXFase3RojoMax, posXActual);

        float posYFinal = posYBaseVarilla;
        float anguloZFinal = 0f;

        if (seguirCurvaDeLaBarra)
        {
            float factorArcoCentro = 4f * porcentajeActualMedidor * (1f - porcentajeActualMedidor);
            posYFinal += factorArcoCentro * alturaExtraEnCentroCurva;
            anguloZFinal = Mathf.Lerp(anguloIzquierdaVerde, anguloDerechaRojoMax, porcentajeActualMedidor);
        }

        planoVarillaIndicadora.anchoredPosition = new Vector2(posXActual, posYFinal);
        planoVarillaIndicadora.localRotation = Quaternion.Euler(0f, 0f, anguloZFinal);
    }

    private void ActualizarVarilla3D(bool instantaneo)
    {
        float anguloObjetivo = angulo3DDetenido;

        if (modoDeFuncionamiento == ModoCalculoVelocidad.PorEstadosDeFase)
        {
            switch (faseActualProtagonista)
            {
                case CrazyCarriageController.MovementStage.Detenido:
                    anguloObjetivo = angulo3DDetenido;
                    break;
                case CrazyCarriageController.MovementStage.Lento:
                    anguloObjetivo = angulo3DFase1Verde;
                    break;
                case CrazyCarriageController.MovementStage.Medio:
                    anguloObjetivo = angulo3DFase2Amarillo;
                    break;
                case CrazyCarriageController.MovementStage.GalopeRapido:
                    anguloObjetivo = angulo3DFase3RojoMax;
                    break;
            }
        }
        else
        {
            float velMax = Mathf.Max(1f, protagonistaController.fastSpeed);
            float tVelocidad = Mathf.Clamp01(protagonistaController.currentSpeed / velMax);
            anguloObjetivo = Mathf.Lerp(angulo3DDetenido, angulo3DFase3RojoMax, tVelocidad);
        }

        anguloActual3D = instantaneo
            ? anguloObjetivo
            : Mathf.Lerp(anguloActual3D, anguloObjetivo, velocidadSuavizadoVarilla * Time.deltaTime);

        porcentajeActualMedidor = Mathf.InverseLerp(angulo3DDetenido, angulo3DFase3RojoMax, anguloActual3D);

        Vector3 eje = (ejeRotacionVarilla3D.sqrMagnitude > 0.001f) ? ejeRotacionVarilla3D.normalized : Vector3.forward;
        modeloVarilla3D.localRotation = Quaternion.Euler(rotacionBaseVarilla3D) * Quaternion.AngleAxis(anguloActual3D, eje);
    }
}
