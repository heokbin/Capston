using UnityEngine;

/// <summary>
/// 게임 UI·분석 텍스트에 사용하는 Pretendard 글꼴을 한곳에서 제공하는 클래스
/// </summary>
public static class GameUIFont
{
    private const string RegularResourcePath = "Fonts/Pretendard-Regular";
    private const string BoldResourcePath = "Fonts/Pretendard-Bold";

#if UNITY_EDITOR
    private const string RegularAssetPath = "Assets/Fonts/Pretendard-1.3.9/public/static/Pretendard-Regular.otf";
    private const string BoldAssetPath = "Assets/Fonts/Pretendard-1.3.9/public/static/Pretendard-Bold.otf";
#endif

    private static Font _regular;
    private static Font _bold;

    public static Font Regular => GetOrLoad(ref _regular, RegularResourcePath, RegularAssetPath);

    public static Font Bold => GetOrLoad(ref _bold, BoldResourcePath, BoldAssetPath);

    private static Font GetOrLoad(ref Font cache, string resourcePath, string assetPath)
    {
        if (cache != null)
        {
            return cache;
        }

#if UNITY_EDITOR
        cache = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>(assetPath);
        if (cache != null)
        {
            return cache;
        }
#endif

        cache = Resources.Load<Font>(resourcePath);
        if (cache == null)
        {
            Debug.LogWarning($"[GameUIFont] Failed to load font at Resources/{resourcePath}. Falling back to LegacyRuntime.");
            cache = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        return cache;
    }
}
