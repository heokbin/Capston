using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 2D 효과음을 화면 밖 숨김 AudioSource 풀에서 재생한다.
/// 위치를 옮기지 않아 에디터 Game 뷰에 오디오 기즈모(스피커/별 모양)가 뜨지 않는다.
/// </summary>
public static class SfxAudioPlayer
{
    private const int PoolSize = 12;
    private static readonly Vector3 HiddenHostPosition = new Vector3(0f, -10000f, 0f);

    private static readonly List<AudioSource> Pool = new List<AudioSource>(PoolSize);
    private static int _nextSourceIndex;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnsureHost()
    {
        if (Pool.Count > 0)
        {
            return;
        }

        CleanupLegacySpawnedSources();

        var hostObject = new GameObject("SfxAudioPlayerHost");
        hostObject.hideFlags = HideFlags.HideInHierarchy;
        hostObject.transform.position = HiddenHostPosition;
        Object.DontDestroyOnLoad(hostObject);

        for (var i = 0; i < PoolSize; i++)
        {
            var source = hostObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.loop = false;
            Pool.Add(source);
        }
    }

    public static AudioSource Play(AudioClip clip, Vector3 position, float volume = 1f, float startTime = 0f)
    {
        if (clip == null)
        {
            return null;
        }

        EnsureHost();

        var source = GetAvailableSource();
        var clampedStartTime = Mathf.Clamp(startTime, 0f, Mathf.Max(0f, clip.length - 0.01f));
        source.clip = clip;
        source.volume = Mathf.Clamp01(volume);
        source.time = clampedStartTime;
        source.Play();
        return source;
    }

    public static void Stop(AudioSource source)
    {
        if (source == null)
        {
            return;
        }

        source.Stop();
        source.clip = null;
    }

    public static void Preload(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }
    }

    private static AudioSource GetAvailableSource()
    {
        for (var i = 0; i < Pool.Count; i++)
        {
            var index = (_nextSourceIndex + i) % Pool.Count;
            var candidate = Pool[index];
            if (!candidate.isPlaying)
            {
                _nextSourceIndex = (index + 1) % Pool.Count;
                return candidate;
            }
        }

        _nextSourceIndex = (_nextSourceIndex + 1) % Pool.Count;
        return Pool[_nextSourceIndex];
    }

    private static void CleanupLegacySpawnedSources()
    {
        var allObjects = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var gameObject in allObjects)
        {
            if (gameObject == null || !gameObject.name.StartsWith("SFX_"))
            {
                continue;
            }

            Object.Destroy(gameObject);
        }
    }
}
