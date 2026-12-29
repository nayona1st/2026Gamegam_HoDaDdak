using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace JHY.EditorTools
{
    /// <summary>
    /// 'Art/Icon'의 그림을 프로젝트 설정(Player)의 아이콘으로 넣는다. 유니티를 열거나 스크립트를 다시 읽을 때 다르면 맞춘다.
    /// 아이콘을 바꾸려면 프로젝트 설정이 아니라 그 폴더의 그림(Icon_크기.png)을 바꾼다.
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectIcon
    {
        private const string Folder = "Assets/JHY/Art/Icon/";
        private const int DefaultSize = 256;

        static ProjectIcon() => EditorApplication.delayCall += Apply;

        private static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var main = Load(DefaultSize);
            if (main == null) return;

            // 실행 파일은 윈도우가 쓰는 크기마다 따로 그린 그림을 쓴다.
            var windows = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Application).Select(size => Load(size) ?? main).ToArray();
            if (PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any).FirstOrDefault() == main
                && PlayerSettings.GetIcons(NamedBuildTarget.Standalone, IconKind.Application).SequenceEqual(windows)) return;

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { main }, IconKind.Any);
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, windows, IconKind.Application);
            AssetDatabase.SaveAssets();
            Debug.Log("프로젝트 아이콘을 바꿨습니다.");
        }

        private static Texture2D Load(int size)
        {
            var path = $"{Folder}Icon_{size}.png";
            if (!File.Exists(path)) return null;
            // 픽셀이 뭉개지지 않게 압축과 부드럽게 하기를 끈다.
            if (AssetImporter.GetAtPath(path) is TextureImporter importer && (importer.textureType != TextureImporterType.Default || importer.filterMode != FilterMode.Point || importer.textureCompression != TextureImporterCompression.Uncompressed || importer.mipmapEnabled || importer.npotScale != TextureImporterNPOTScale.None))
            {
                importer.textureType = TextureImporterType.Default;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
