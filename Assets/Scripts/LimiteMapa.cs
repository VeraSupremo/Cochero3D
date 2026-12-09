using UnityEngine;

/// <summary>
/// Límite invisible del mapa (cubo vacío con BoxCollider).
/// Cuando el coche/carruaje choca o entra en este límite, activa el mismo rescate
/// de cuando queda atorado o cae a una zanja: lo devuelve a la última posición segura
/// y parpadea 3 veces.
/// En el Editor (vista Scene) se dibuja como una caja semitransparente para poder ajustarlo a mano.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class LimiteMapa : MonoBehaviour
{
    [Header("Configuración del Límite")]
    [Tooltip("Mensaje que aparecerá en consola al tocar este límite")]
    public string razonRespawn = "Choque con límite del mapa";

    [Tooltip("Distancia adicional en metros que empuja al coche hacia atrás al chocar para que no quede atorado en la pared")]
    public float distanciaEmpujeHaciaAtras = 8.0f;

    [Tooltip("Color con el que se ve este cubo invisible en la vista Scene del Editor (no se ve en el juego)")]
    public Color colorGizmoEnEditor = new Color(1f, 0.25f, 0.15f, 0.22f);

    private BoxCollider boxCollider;

    private void Reset()
    {
        ConfigurarColliderInvisible();
    }

    private void Awake()
    {
        ConfigurarColliderInvisible();
    }

    private void ConfigurarColliderInvisible()
    {
        boxCollider = GetComponent<BoxCollider>();
        if (boxCollider == null)
        {
            boxCollider = gameObject.AddComponent<BoxCollider>();
        }
        boxCollider.isTrigger = true;

        // Asegurar que sea completamente invisible si alguien agregó un MeshRenderer por error
        MeshRenderer mr = GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.enabled = false;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        VerificarChoqueConCoche(other);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision != null)
        {
            VerificarChoqueConCoche(collision.collider);
        }
    }

    private void VerificarChoqueConCoche(Collider col)
    {
        if (col == null) return;

        // 1. Buscar si el collider pertenece a los caballos (CrazyCarriageController)
        CrazyCarriageController controller = col.GetComponentInParent<CrazyCarriageController>();

        // 2. Si chocó la Carroza (que está desparentada en ejecución), buscar al controlador activo
        if (controller == null && col.transform.root.name.IndexOf("Carroza", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            controller = FindAnyObjectByType<CrazyCarriageController>();
        }

        if (controller != null && !controller.estaRespawnando)
        {
            Vector3 direccionHaciaAtras = -controller.GetWorldForward();
            controller.EjecutarRespawnDesdeLimite(direccionHaciaAtras, distanciaEmpujeHaciaAtras, $"{razonRespawn} ({gameObject.name})");
        }
    }

    private void OnDrawGizmos()
    {
        if (boxCollider == null) boxCollider = GetComponent<BoxCollider>();
        if (boxCollider == null) return;

        Matrix4x4 matrizOriginal = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;

        Gizmos.color = colorGizmoEnEditor;
        Gizmos.DrawCube(boxCollider.center, boxCollider.size);

        Gizmos.color = new Color(colorGizmoEnEditor.r, colorGizmoEnEditor.g, colorGizmoEnEditor.b, 0.9f);
        Gizmos.DrawWireCube(boxCollider.center, boxCollider.size);

        Gizmos.matrix = matrizOriginal;
    }
}
