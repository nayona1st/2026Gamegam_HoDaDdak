using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace JHY.EditorTools
{
    /// <summary>메뉴 'JHY > 실행 파일 만들기'. 항상 JHY 씬만 넣어서 빈 게임이 만들어지는 실수를 막는다.</summary>
    public static class BuildMenu
    {
        private const string ScenePath = "Assets/JHY/Scene/JHY.unity";
        private const string OutputPath = "Builds/JHYTest/JHYTest.exe";

        [MenuItem("JHY/실행 파일 만들기")]
        private static void Build()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            if (report.summary.result == BuildResult.Succeeded) EditorUtility.RevealInFinder(Path.GetFullPath(OutputPath));
            else Debug.LogError($"실행 파일을 만들지 못했습니다: {report.summary.result}, 오류 {report.summary.totalErrors}개");
        }
    }
}
