using UnityEditor;
using UnityEngine;

/// <summary>
/// Agrega automáticamente MeshCollider exacto (convex = false) a:
/// 1) Cada calle, cruce, vereda, esquina, diagonal, mediana, plaza y losa de manzana en Ciudad_Talca_Armada.fbx
/// 2) Todos los vehículos de calle (autos, patrullas, camionetas L200, camiones Truck) en Ciudad_Talca_Armada.fbx
/// 3) Los modelos de micros (MicroAbate.fbx y MicroTaxutal.fbx)
/// Sin tocar los edificios. También desactiva cualquier cámara embebida en el FBX.
/// </summary>
public class CiudadTalcaCollidersPostprocessor : AssetPostprocessor
{
    public override uint GetVersion() => 2;

    private void OnPostprocessModel(GameObject root)
    {
        if (root == null) return;

        string path = (assetPath ?? "").Replace('\\', '/');
        bool esCiudadTalca = path.EndsWith("Ciudad_Talca_Armada.fbx", System.StringComparison.OrdinalIgnoreCase);
        bool esMicro = path.EndsWith("MicroAbate.fbx", System.StringComparison.OrdinalIgnoreCase) ||
                       path.EndsWith("MicroTaxutal.fbx", System.StringComparison.OrdinalIgnoreCase);

        if (!esCiudadTalca && !esMicro)
        {
            return;
        }

        int callesYVeredas = 0;
        int vehiculos = 0;

        MeshFilter[] filtros = root.GetComponentsInChildren<MeshFilter>(true);
        foreach (MeshFilter mf in filtros)
        {
            if (mf == null || mf.sharedMesh == null) continue;

            bool esSuelo = esCiudadTalca && ColisionadorCallesYVeredas.EsMallaDeCalleOVereda(mf.gameObject.name, true);
            bool esVehiculo = esMicro || (esCiudadTalca && ColisionadorCallesYVeredas.EsVehiculoEnJerarquia(mf.transform));

            if (!esSuelo && !esVehiculo)
            {
                continue;
            }

            MeshCollider mc = mf.GetComponent<MeshCollider>();
            if (mc == null)
            {
                mc = mf.gameObject.AddComponent<MeshCollider>();
            }
            mc.sharedMesh = mf.sharedMesh;
            mc.convex = false;

            if (esSuelo) callesYVeredas++;
            if (esVehiculo) vehiculos++;
        }

        if (esCiudadTalca)
        {
            Camera[] camarasEmbebidas = root.GetComponentsInChildren<Camera>(true);
            foreach (Camera cam in camarasEmbebidas)
            {
                if (cam != null)
                {
                    cam.enabled = false;
                }
            }
        }

        Debug.Log($"[CiudadTalcaCollidersPostprocessor] '{path}': {callesYVeredas} MeshColliders de calles/veredas y {vehiculos} de vehículos.");
    }

    [MenuItem("Tools/Cochero3D/Reimportar Colliders Calles, Veredas y Vehículos")]
    public static void ReimportarMapaYVehiculos()
    {
        string[] rutas =
        {
            "Assets/Models/Talca/Ciudad_Talca_Armada.fbx",
            "Assets/Models/Talca/Centro/Ciudad_Talca_Armada.fbx",
            "Assets/Models/MicroAbate.fbx",
            "Assets/Models/MicroTaxutal.fbx",
            "Assets/Models/Talca/Centro/MicroAbate.fbx",
            "Assets/Models/Talca/Centro/MicroTaxutal.fbx"
        };

        foreach (string ruta in rutas)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ruta) != null)
            {
                AssetDatabase.ImportAsset(ruta, ImportAssetOptions.ForceUpdate);
            }
        }
    }
}
