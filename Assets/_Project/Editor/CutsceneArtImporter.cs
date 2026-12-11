using UnityEditor;

// Importa as imagens das cutscenes (Resources/CutScenes) sem reduzir para
// potência de 2 e sem mipmaps, para aparecerem nítidas em tela cheia.
[InitializeOnLoad]
public class CutsceneArtImporter : AssetPostprocessor
{
    private const string Pasta = "Assets/_Project/Resources/CutScenes";

    // Se as imagens foram importadas antes deste script existir, reimporta uma vez.
    static CutsceneArtImporter()
    {
        EditorApplication.delayCall += () =>
        {
            if (!AssetDatabase.IsValidFolder(Pasta))
            {
                return;
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Pasta }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is TextureImporter importer &&
                    importer.npotScale != TextureImporterNPOTScale.None)
                {
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }
            }
        };
    }

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Pasta + "/"))
        {
            return;
        }

        TextureImporter importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.wrapMode = UnityEngine.TextureWrapMode.Clamp;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
    }
}
