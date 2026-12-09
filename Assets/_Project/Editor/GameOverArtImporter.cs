using System;
using UnityEditor;

// Importa as artes das telas de Game Over e de Vitória como Sprite, sem
// reduzir o tamanho (por padrão o Unity encolheria a imagem 1344x756 para
// potência de 2).
[InitializeOnLoad]
public class GameOverArtImporter : AssetPostprocessor
{
    private static readonly string[] ArtPaths =
    {
        "Assets/_Project/Resources/UI/GameOver_Fundo.jpg",
        "Assets/_Project/Resources/UI/Vitoria_Fundo.jpg",
    };

    // Se a imagem foi importada antes deste script existir, reimporta uma vez.
    static GameOverArtImporter()
    {
        EditorApplication.delayCall += () =>
        {
            foreach (string path in ArtPaths)
            {
                if (AssetImporter.GetAtPath(path) is TextureImporter importer &&
                    importer.textureType != TextureImporterType.Sprite)
                {
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }
            }
        };
    }

    private void OnPreprocessTexture()
    {
        if (Array.IndexOf(ArtPaths, assetPath) < 0)
        {
            return;
        }

        TextureImporter importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
    }
}
