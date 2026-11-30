using UnityEditor;

// Автонастройка: все картинки в папке «Дело_313» импортируются как Sprite в хорошем качестве.
public class CaseFileImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Contains("Дело_313")) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.maxTextureSize = 2048;
        ti.mipmapEnabled = false;
        ti.filterMode = UnityEngine.FilterMode.Bilinear;
    }
}
