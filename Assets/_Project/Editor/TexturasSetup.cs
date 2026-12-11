using UnityEditor;
using UnityEngine;

// Texturas de Assets/_Project/Art/Texturas (vindas da pasta Bip_project/Texturas).
// Menu: Bip_project/Texturas/Criar Materiais das Texturas
// Cria um material URP Lit para cada textura, repetindo (tiling) e com brilho
// (emissão) nas partes que já brilham na imagem: as luzes azuis das
// engrenagens, as faixas vermelhas das placas e a lava da grade da forja.
// Depois é só arrastar o material para uma parede ou chão.
public static class TexturasSetup
{
    private const string Pasta = "Assets/_Project/Art/Texturas";

    private static readonly (string textura, string material, float emissao)[] Itens =
    {
        ("Textura_Engrenagens_Bronze", "Mat_Engrenagens_Bronze", 0.25f),
        ("Textura_Placas_Aco", "Mat_Placas_Aco", 0.15f),
        ("Textura_Grade_Forja", "Mat_Grade_Forja", 0.6f),
    };

    [MenuItem("Bip_project/Texturas/Criar Materiais das Texturas")]
    private static void CriarMateriais()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null)
        {
            EditorUtility.DisplayDialog("Texturas", "Shader URP Lit não encontrado.", "OK");
            return;
        }

        int criados = 0;
        foreach (var item in Itens)
        {
            string caminhoTextura = $"{Pasta}/{item.textura}.jpeg";
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(caminhoTextura);
            if (tex == null)
            {
                Debug.LogWarning($"Textura não encontrada: {caminhoTextura}");
                continue;
            }

            // Textura que se repete sem costura nas paredes e chãos.
            TextureImporter imp = AssetImporter.GetAtPath(caminhoTextura) as TextureImporter;
            if (imp != null && (imp.wrapMode != TextureWrapMode.Repeat || imp.maxTextureSize < 1024))
            {
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.maxTextureSize = Mathf.Max(imp.maxTextureSize, 1024);
                imp.SaveAndReimport();
            }

            string caminhoMat = $"{Pasta}/{item.material}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminhoMat);
            bool novo = mat == null;
            if (novo)
            {
                mat = new Material(lit);
            }

            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Metallic", 0.6f);
            mat.SetFloat("_Smoothness", 0.35f);
            mat.SetTexture("_EmissionMap", tex);
            mat.SetColor("_EmissionColor", Color.white * item.emissao);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

            if (novo)
            {
                AssetDatabase.CreateAsset(mat, caminhoMat);
            }
            else
            {
                EditorUtility.SetDirty(mat);
            }

            criados++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"Texturas: {criados} material(is) URP Lit em {Pasta}.");
        EditorUtility.DisplayDialog("Texturas", $"{criados} material(is) criados em {Pasta}.\nArraste-os para paredes e chãos.", "OK");
    }
}
