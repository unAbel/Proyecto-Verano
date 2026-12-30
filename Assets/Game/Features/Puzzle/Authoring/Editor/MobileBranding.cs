using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace ChainFall.Features.Puzzle.Authoring
{
    public static class MobileBranding
    {
        private const string Icon = "Assets/Game/Branding/ChainFallIcon.png";
        private const string Mark = "Assets/Game/Branding/ChainFallMark.png";

        [MenuItem("ChainFall/Apply mobile branding")]
        public static void Apply()
        {
            Configure(Icon, false);
            Configure(Mark, true);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Icon);
            var logo = AssetDatabase.LoadAssetAtPath<Sprite>(Mark);
            if (!texture || !logo) throw new InvalidOperationException("Missing mobile branding.");
            var sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Unknown, IconKind.Any);
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, Enumerable.Repeat(texture, sizes.Length).ToArray(), IconKind.Any);
            var target = NamedBuildTarget.iOS;
            var count = 0;
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(target))
            {
                var slots = PlayerSettings.GetPlatformIcons(target, kind);
                foreach (var slot in slots)
                {
                    slot.SetTexture(texture, 0);
                    count++;
                }
                PlayerSettings.SetPlatformIcons(target, kind, slots);
            }
            PlayerSettings.SplashScreen.backgroundColor = new Color32(13, 22, 48, 255);
            var logos = PlayerSettings.SplashScreen.logos.ToList();
            if (!logos.Any(item => item.logo == logo))
                logos.Add(PlayerSettings.SplashScreenLogo.Create(2f, logo));
            PlayerSettings.SplashScreen.logos = logos.ToArray();
            PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.Minimal);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Minimal);
            AssetDatabase.SaveAssets();
            Debug.Log($"ChainFall report default icons {sizes.Length}, iOS {count}, splash {logos.Count}");
        }

        private static void Configure(string path, bool sprite)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
            if (sprite) importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = sprite;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
    }
}
