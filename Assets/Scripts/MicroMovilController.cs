using UnityEngine;
using UnityEngine.Splines;

/// <summary>
/// Controla la velocidad de avance y estabiliza la rotación vertical de la micro móvil
/// que recorre un Spline en Talca Actual, evitando que vaya demasiado rápido o que se
/// voltee/incline al tomar las vueltas y curvas del circuito.
/// </summary>
[DisallowMultipleComponent]
public class MicroMovilController : MonoBehaviour
{
    [Header("Velocidad del Recorrido")]
    [Tooltip("Velocidad constante de la micro en metros por segundo (ej. 7 a 9 m/s es una velocidad urbana realista)")]
    [Min(0.5f)]
    public float velocidadMetrosPorSegundo = 8f;

    [Header("Estabilización de Giros")]
    [Tooltip("Mantiene siempre el techo apuntando hacia arriba (eje Y mundial) para impedir que la micro se voltee en las curvas")]
    public bool mantenerVerticalSiempreDerecha = true;

    [Tooltip("Suavidad del giro horizontal al entrar en las curvas (0 = giro instantáneo sobre la ruta, mayor valor = transición más suave)")]
    [Range(0f, 30f)]
    public float suavizadoGiro = 6f;

    [Header("Orientación del Modelo 3D (Blender FBX)")]
    [Tooltip("Eje local del modelo que apunta hacia adelante (en el FBX de la micro es X- para que la cabina vaya al frente)")]
    public SplineComponent.AlignAxis ejeFrontalModelo = SplineComponent.AlignAxis.NegativeXAxis;

    [Tooltip("Eje local del modelo que apunta hacia el techo (en los FBX de micro desde Blender es Z+)")]
    public SplineComponent.AlignAxis ejeSuperiorModelo = SplineComponent.AlignAxis.ZAxis;

    [Header("Múltiples Micros en el Recorrido")]
    [Tooltip("Cantidad de micros adicionales iguales que se generan repartidas por el mismo recorrido (ej. 3 = 4 micros en total)")]
    [Range(0, 8)]
    public int copiasAdicionalesEnRecorrido = 3;

    private SplineAnimate splineAnimate;
    private Quaternion rotacionBaseEjes = Quaternion.identity;
    private Quaternion rotacionSuavizadaActual = Quaternion.identity;
    private Vector3 posicionAnterior;
    private bool rotacionInicializada = false;
    private bool esCopiaGenerada = false;
    private static bool bloqueandoCreacionCopias = false;

    private void Awake()
    {
        TryGetComponent(out splineAnimate);
        ActualizarRotacionBaseEjes();
        ConfigurarSplineAnimate();
        AsegurarFisicaSinVolcamiento();
    }

    private void OnEnable()
    {
        TryGetComponent(out splineAnimate);
        ActualizarRotacionBaseEjes();
        ConfigurarSplineAnimate();
        rotacionInicializada = false;
        posicionAnterior = transform.position;
    }

    private void Start()
    {
        if (!esCopiaGenerada && !bloqueandoCreacionCopias && copiasAdicionalesEnRecorrido > 0)
        {
            GenerarMicrosAdicionalesEnRecorrido();
        }
    }

    private void OnValidate()
    {
        if (ejeSuperiorModelo == ejeFrontalModelo ||
            ((int)ejeSuperiorModelo % 3) == ((int)ejeFrontalModelo % 3))
        {
            ejeSuperiorModelo = ejeFrontalModelo == SplineComponent.AlignAxis.ZAxis
                ? SplineComponent.AlignAxis.YAxis
                : SplineComponent.AlignAxis.ZAxis;
        }

        TryGetComponent(out splineAnimate);
        ActualizarRotacionBaseEjes();
        ConfigurarSplineAnimate();
    }

    private void LateUpdate()
    {
        if (!mantenerVerticalSiempreDerecha)
        {
            posicionAnterior = transform.position;
            return;
        }

        if (!ObtenerDireccionHorizontal(out Vector3 direccionHorizontal))
        {
            posicionAnterior = transform.position;
            return;
        }

        Quaternion rotacionObjetivo = Quaternion.LookRotation(direccionHorizontal, Vector3.up) * rotacionBaseEjes;

        if (!rotacionInicializada)
        {
            rotacionSuavizadaActual = rotacionObjetivo;
            rotacionInicializada = true;
        }
        else if (Time.deltaTime > 0f)
        {
            if (suavizadoGiro > 0f)
            {
                float factor = 1f - Mathf.Exp(-suavizadoGiro * Time.deltaTime);
                rotacionSuavizadaActual = Quaternion.Slerp(rotacionSuavizadaActual, rotacionObjetivo, factor);
            }
            else
            {
                rotacionSuavizadaActual = rotacionObjetivo;
            }
        }

        transform.rotation = rotacionSuavizadaActual;
        posicionAnterior = transform.position;
    }

    /// <summary>
    /// Configura el componente SplineAnimate para usar velocidad constante en m/s
    /// y la orientación correcta del modelo FBX (frente y techo).
    /// </summary>
    public void ConfigurarSplineAnimate()
    {
        if (splineAnimate == null) return;

        splineAnimate.AnimationMethod = SplineAnimate.Method.Speed;
        splineAnimate.Alignment = SplineAnimate.AlignmentMode.SplineElement;

        if (splineAnimate.ObjectForwardAxis == ejeSuperiorModelo)
        {
            splineAnimate.ObjectUpAxis = ejeSuperiorModelo;
            splineAnimate.ObjectForwardAxis = ejeFrontalModelo;
        }
        else
        {
            splineAnimate.ObjectForwardAxis = ejeFrontalModelo;
            splineAnimate.ObjectUpAxis = ejeSuperiorModelo;
        }

        splineAnimate.MaxSpeed = Mathf.Max(0.5f, velocidadMetrosPorSegundo);
    }

    /// <summary>
    /// Si la micro tiene Rigidbody, lo vuelve cinemático y bloquea rotaciones X/Z
    /// para evitar volteos por colisiones físicas.
    /// </summary>
    private void AsegurarFisicaSinVolcamiento()
    {
        if (!TryGetComponent(out Rigidbody rb)) return;

        rb.isKinematic = true;
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
    }

    /// <summary>
    /// Crea copias adicionales de la misma micro distribuidas equitativamente a lo largo del Spline.
    /// </summary>
    private void GenerarMicrosAdicionalesEnRecorrido()
    {
        if (splineAnimate == null || splineAnimate.Container == null) return;

        bloqueandoCreacionCopias = true;
        try
        {
            int totalMicros = 1 + copiasAdicionalesEnRecorrido;
            float offsetBase = splineAnimate.StartOffset;

            for (int i = 1; i <= copiasAdicionalesEnRecorrido; i++)
            {
                GameObject copia = Instantiate(gameObject, transform.parent);
                copia.name = $"{gameObject.name}_Movil_{i + 1}";

                if (copia.TryGetComponent(out MicroMovilController controladorCopia))
                {
                    controladorCopia.esCopiaGenerada = true;
                    controladorCopia.copiasAdicionalesEnRecorrido = 0;
                    controladorCopia.rotacionInicializada = false;
                    controladorCopia.ConfigurarSplineAnimate();
                }

                if (copia.TryGetComponent(out SplineAnimate animateCopia))
                {
                    float offsetRepartido = Mathf.Repeat(offsetBase + ((float)i / totalMicros), 1f);
                    animateCopia.StartOffset = offsetRepartido;
                    animateCopia.Restart(animateCopia.PlayOnAwake);
                }
            }
        }
        finally
        {
            bloqueandoCreacionCopias = false;
        }
    }

    private void ActualizarRotacionBaseEjes()
    {
        Vector3 frente = ObtenerVectorDeEje(ejeFrontalModelo);
        Vector3 arriba = ObtenerVectorDeEje(ejeSuperiorModelo);

        if (Mathf.Abs(Vector3.Dot(frente, arriba)) > 0.99f)
        {
            arriba = Mathf.Abs(frente.z) < 0.9f ? Vector3.forward : Vector3.up;
        }

        rotacionBaseEjes = Quaternion.Inverse(Quaternion.LookRotation(frente, arriba));
    }

    private bool ObtenerDireccionHorizontal(out Vector3 direccionHorizontal)
    {
        // SplineAnimate.Update() ya orientó ejeFrontalModelo hacia la tangente actual del Spline
        if (splineAnimate != null && splineAnimate.Alignment != SplineAnimate.AlignmentMode.None)
        {
            Vector3 frenteMundial = transform.rotation * ObtenerVectorDeEje(ejeFrontalModelo);
            frenteMundial.y = 0f;
            if (frenteMundial.sqrMagnitude > 0.0001f)
            {
                direccionHorizontal = frenteMundial.normalized;
                return true;
            }
        }

        // Respaldo por desplazamiento horizontal entre frames
        Vector3 delta = transform.position - posicionAnterior;
        delta.y = 0f;
        if (delta.sqrMagnitude > 0.000001f)
        {
            direccionHorizontal = delta.normalized;
            return true;
        }

        direccionHorizontal = Vector3.zero;
        return false;
    }

    private static Vector3 ObtenerVectorDeEje(SplineComponent.AlignAxis eje)
    {
        switch (eje)
        {
            case SplineComponent.AlignAxis.XAxis: return Vector3.right;
            case SplineComponent.AlignAxis.YAxis: return Vector3.up;
            case SplineComponent.AlignAxis.ZAxis: return Vector3.forward;
            case SplineComponent.AlignAxis.NegativeXAxis: return Vector3.left;
            case SplineComponent.AlignAxis.NegativeYAxis: return Vector3.down;
            case SplineComponent.AlignAxis.NegativeZAxis: return Vector3.back;
            default: return Vector3.forward;
        }
    }
}
