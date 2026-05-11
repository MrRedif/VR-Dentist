using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;

public class SDFPreviewWindow : EditorWindow
{
    public Texture3D combinedTexture;
    private Material previewMat;
    private float sliceX = 0.5f, sliceY = 0.5f, sliceZ = 0.5f;

    [MenuItem("Tools/Dental SDF Previewer")]
    public static void ShowWindow() => GetWindow<SDFPreviewWindow>("SDF Previewer");

    private void OnGUI()
    {
        combinedTexture = (Texture3D)EditorGUILayout.ObjectField("3D Texture", combinedTexture, typeof(Texture3D), false);

        if (combinedTexture == null)
        {
            EditorGUILayout.HelpBox("Lütfen önizlemek için bir 3D Texture seçin.", MessageType.Info);
            return;
        }

        if (previewMat == null) previewMat = new Material(Shader.Find("Hidden/SDF3DPreview"));

        // Sürgüler
        sliceX = EditorGUILayout.Slider("X Slice (YZ Plane)", sliceX, 0, 1);
        sliceY = EditorGUILayout.Slider("Y Slice (XZ Plane)", sliceY, 0, 1);
        sliceZ = EditorGUILayout.Slider("Z Slice (XY Plane)", sliceZ, 0, 1);

        EditorGUILayout.Space(10);

        // 3'lü Panel Görünümü
        float panelSize = (position.width / 3) - 10;
        EditorGUILayout.BeginHorizontal();

        DrawAxisPreview("XY (Front)", 0, sliceZ, panelSize);
        DrawAxisPreview("XZ (Top)", 1, sliceY, panelSize);
        DrawAxisPreview("YZ (Side)", 2, sliceX, panelSize);

        EditorGUILayout.EndHorizontal();
    }

    void DrawAxisPreview(string label, int axis, float slice, float size)
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(size));
        GUILayout.Label(label, EditorStyles.boldLabel);

        // Shader parametrelerini ayarla
        previewMat.SetFloat("_Slice", slice);
        previewMat.SetInt("_Axis", axis);

        // Asýl 3D texture'ý bizim özel ismimize atýyoruz
        previewMat.SetTexture("_VolumeTex", combinedTexture);

        Rect rect = GUILayoutUtility.GetRect(size, size);

        // Burada Texture2D.whiteTexture gönderiyoruz. 
        // Unity bunu shader'daki (varsa) _MainTex'e atamaya çalýþýr. 
        // Shader'da _MainTex tanýmlamadýðýmýz için hata vermeyecektir.
        EditorGUI.DrawPreviewTexture(rect, Texture2D.whiteTexture, previewMat);

        EditorGUILayout.EndVertical();
    }
}