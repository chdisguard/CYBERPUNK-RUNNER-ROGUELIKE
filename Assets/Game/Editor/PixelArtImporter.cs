using System;
using UnityEditor;
using UnityEngine;

internal sealed class PixelArtImporter : AssetPostprocessor
{
    // Preserve slicing and manual overrides on subsequent imports.
    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Game/PixelArt/", StringComparison.Ordinal)
            || !assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            || assetImporter is not TextureImporter texture
            || !texture.importSettingsMissing)
            return;

        if(assetPath.StartsWith("Assets/Game/PixelArt/Resources/Sprites/Regions/",StringComparison.Ordinal))
            texture.maxTextureSize = 4096;
        texture.textureType = TextureImporterType.Sprite;
        texture.spriteImportMode = SpriteImportMode.Single;
        texture.spritePixelsPerUnit = 32f;
        texture.filterMode = FilterMode.Point;
        texture.textureCompression = TextureImporterCompression.Uncompressed;
        texture.mipmapEnabled = false;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.alphaIsTransparency = true;
        texture.npotScale = TextureImporterNPOTScale.None;
    }
}
