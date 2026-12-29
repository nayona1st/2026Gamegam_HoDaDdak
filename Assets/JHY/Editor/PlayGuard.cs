using UnityEditor;

namespace JHY.EditorTools
{
    /// <summary>
    /// 재생하는 동안에는 바뀐 스크립트를 불러오지 않고, 재생을 멈춘 다음에 한꺼번에 불러온다.
    /// 재생 중에 다시 컴파일되면 게임 안의 값이 모두 사라져서 매 프레임 오류가 나고 심하게 느려진다.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayGuard
    {
        private static bool locked;

        static PlayGuard()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode) Lock();
                else if (state == PlayModeStateChange.EnteredEditMode) Unlock();
            };
        }

        private static void Lock()
        {
            if (locked) return;
            locked = true;
            AssetDatabase.DisallowAutoRefresh();
            EditorApplication.LockReloadAssemblies();
        }

        private static void Unlock()
        {
            if (!locked) return;
            locked = false;
            EditorApplication.UnlockReloadAssemblies();
            AssetDatabase.AllowAutoRefresh();
            AssetDatabase.Refresh();
        }
    }
}
