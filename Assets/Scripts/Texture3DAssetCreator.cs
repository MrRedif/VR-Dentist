#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

public class Texture3DAssetCreator : EditorWindow
{
    public Texture3D texR;
    public Texture3D texG;
    public Texture3D texB;
    public string fileName = "CombinedTexture3D";

    [MenuItem("Tools/3D Texture Combiner")]
    public static void ShowWindow()
    {
        GetWindow<Texture3DAssetCreator>("3D Texture Combiner");
    }

    private void OnGUI()
    {
        texR = (Texture3D)EditorGUILayout.ObjectField("Red Channel (3D)", texR, typeof(Texture3D), false);
        texG = (Texture3D)EditorGUILayout.ObjectField("Green Channel (3D)", texG, typeof(Texture3D), false);
        texB = (Texture3D)EditorGUILayout.ObjectField("Blue Channel (3D)", texB, typeof(Texture3D), false);
        fileName = EditorGUILayout.TextField("File Name", fileName);

        if (GUILayout.Button("Combine and Save Asset"))
        {
            if (texR == null || texG == null || texB == null)
            {
                Debug.LogError("Lütfen 3 texture'ý da seçin!");
                return;
            }
            SaveCombined3DTexture();
        }
    }

    void SaveCombined3DTexture()
    {
        int width = texR.width;
        int height = texR.height;
        int depth = texR.depth;

        // Çýktý formatý: RGB24 veya daha yüksek hassasiyet gerekirse RGBA32
        Texture3D combinedTex = new Texture3D(width, height, depth, TextureFormat.RGB24, false);

        Color[] pixelsR = texR.GetPixels();
        Color[] pixelsG = texG.GetPixels();
        Color[] pixelsB = texB.GetPixels();
        Color[] outputPixels = new Color[pixelsR.Length];

        for (int i = 0; i < pixelsR.Length; i++)
        {
            // Her texture'ýn sadece R kanalýndaki veriyi alýp yeni kanalýna atýyoruz
            outputPixels[i] = new Color(pixelsR[i].r, pixelsG[i].r, pixelsB[i].r);
        }

        combinedTex.SetPixels(outputPixels);
        combinedTex.Apply();

        // Asset olarak kaydetme iþlemi
        string path = "Assets/" + fileName + ".asset";
        AssetDatabase.CreateAsset(combinedTex, path);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("3D Texture baþarýyla kaydedildi: " + path);
    }
}
#endif