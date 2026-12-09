using UnityEngine;

/// <summary>
/// Asegura que todas las mallas de calles, cruces, veredas, esquinas, diagonal, medianas,
/// plaza y suelo de manzanas —y opcionalmente los vehículos estacionados en las calles
/// (autos, camionetas, camiones y micros)— tengan su MeshCollider exacto activo antes de que
/// inicie el vehículo, sin tocar los edificios.
/// </summary>
[DefaultExecutionOrder(-100)]
public class ColisionadorCallesYVeredas : MonoBehaviour
{
    [Header("Opciones de Colisionadores del Mapa")]
    [Tooltip("Incluir también el suelo interior de las manzanas, medianas y Plaza de Armas para evitar cualquier hueco en el piso")]
    public bool incluirSueloManzanasYPlaza = true;

    [Tooltip("Agregar MeshCollider ajustado a los bordes exactos de los vehículos en las calles (autos, camionetas, camiones y micros)")]
    public bool incluirVehiculosEnCalles = true;

    [Header("Resumen (Solo Lectura)")]
    public int collidersExistentes = 0;
    public int collidersAgregados = 0;
    public int collidersVehiculos = 0;

    private void Awake()
    {
        AsegurarCollidersDeCallesYVeredas();
    }

    [ContextMenu("Aplicar MeshColliders a Calles, Veredas y Vehículos")]
    public void AsegurarCollidersDeCallesYVeredas()
    {
        // Si la raíz tiene un MeshCollider vacío (sin Mesh), lo desactivamos para evitar avisos de PhysX
        MeshCollider rootMc = GetComponent<MeshCollider>();
        if (rootMc != null && rootMc.sharedMesh == null)
        {
            rootMc.enabled = false;
        }

        collidersExistentes = 0;
        collidersAgregados = 0;
        collidersVehiculos = 0;

        MeshFilter[] filtros = GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < filtros.Length; i++)
        {
            MeshFilter mf = filtros[i];
            if (mf == null || mf.sharedMesh == null) continue;

            bool esCalleOVereda = EsMallaDeCalleOVereda(mf.gameObject.name, incluirSueloManzanasYPlaza);
            bool esVehiculo = incluirVehiculosEnCalles && EsVehiculoEnJerarquia(mf.transform);

            if (!esCalleOVereda && !esVehiculo)
            {
                continue;
            }

            MeshCollider mc = mf.GetComponent<MeshCollider>();
            if (mc == null)
            {
                mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;
                collidersAgregados++;
            }
            else
            {
                if (mc.sharedMesh == null)
                {
                    mc.sharedMesh = mf.sharedMesh;
                }
                mc.convex = false;
                mc.enabled = true;
                collidersExistentes++;
            }

            if (esVehiculo)
            {
                collidersVehiculos++;
            }
        }
    }

    /// <summary>
    /// Identifica minuciosamente todas las mallas transitables de calles, cruces, veredas,
    /// esquinas, diagonal, medianas, plaza y losas de manzanas de Ciudad_Talca_Armada,
    /// excluyendo edificios (Cube*, casas, etc.), árboles y mobiliario.
    /// </summary>
    public static bool EsMallaDeCalleOVereda(string nombreObjeto, bool incluirSueloManzanasYPlaza = true)
    {
        if (string.IsNullOrEmpty(nombreObjeto)) return false;

        string n = nombreObjeto.Trim().ToLowerInvariant();

        // Calles, cruces, diagonal, veredas y esquinas de vereda
        if (n.StartsWith("calle_") ||
            n.StartsWith("cruce") ||
            n.StartsWith("ver_") ||
            n.StartsWith("vereda") ||
            n.StartsWith("esq_") ||
            n.StartsWith("diagonal_completa"))
        {
            return true;
        }

        // Suelos transitables de manzanas, medianas y Plaza de Armas (evita huecos entre veredas)
        if (incluirSueloManzanasYPlaza)
        {
            if (n.StartsWith("manzanas_") ||
                n.StartsWith("mediana_") ||
                n.StartsWith("plaza_de_armas") ||
                n.StartsWith("pasto_jardin_plaza") ||
                n.StartsWith("solera_jardin_plaza"))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Identifica todos los vehículos de las calles (autos, camionetas, patrullas, camiones y micros)
    /// evitando falsos positivos como arbustos ("arbusto" contiene "bus").
    /// </summary>
    public static bool EsMallaDeVehiculoDeCalle(string nombreObjeto)
    {
        if (string.IsNullOrEmpty(nombreObjeto)) return false;

        string n = nombreObjeto.Trim().ToLowerInvariant();

        return n.StartsWith("1377 car") ||
               n.StartsWith("cop_backwheels_") ||
               n.StartsWith("l200") ||
               n.StartsWith("normalcar1_") ||
               n.StartsWith("normalcar2_") ||
               n.StartsWith("truck") ||
               n.StartsWith("microabate") ||
               n.StartsWith("microtaxutal");
    }

    /// <summary>
    /// Comprueba si un Transform (o su padre inmediato, p. ej. MicroAbate/Cube) corresponde a un vehículo de calle.
    /// </summary>
    public static bool EsVehiculoEnJerarquia(Transform t)
    {
        Transform actual = t;
        int pasos = 0;
        while (actual != null && pasos < 3)
        {
            if (EsMallaDeVehiculoDeCalle(actual.name))
            {
                return true;
            }
            actual = actual.parent;
            pasos++;
        }
        return false;
    }
}
