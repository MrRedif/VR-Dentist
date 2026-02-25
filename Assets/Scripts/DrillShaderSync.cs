using UnityEngine;

[ExecuteInEditMode]
public class DrillShaderSync : MonoBehaviour
{
    private Material mat;

    void Start()
    {
        mat = GetComponent<Renderer>().sharedMaterial;
    }

    void Update()
    {
        if (mat != null)
        {
            Matrix4x4 worldToLocal = transform.worldToLocalMatrix;
            mat.SetMatrix("_WorldToDrillLocal", worldToLocal);
        }
    }
}