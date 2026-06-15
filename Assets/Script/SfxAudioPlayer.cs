using UnityEngine;

/// <summary>
/// 효과음을 독립 AudioSource로 재생해 서로 끊기지 않게 하는 유틸리티
/// </summary>
public static class SfxAudioPlayer
{
    public static AudioSource Play(AudioClip clip, Vector3 position, float volume = 1f, float startTime = 0f)
    {
        if (clip == null)
        {
            return null;
        }

        var clampedStartTime = Mathf.Clamp(startTime, 0f, Mathf.Max(0f, clip.length - 0.01f));
        var audioObject = new GameObject($"SFX_{clip.name}");
        audioObject.transform.position = position;

        var source = audioObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.clip = clip;
        source.volume = Mathf.Clamp01(volume);
        source.time = clampedStartTime;
        source.Play();

        Object.Destroy(audioObject, clip.length - clampedStartTime + 0.1f);
        return source;
    }

    public static void Stop(AudioSource source)
    {
        if (source == null)
        {
            return;
        }

        Object.Destroy(source.gameObject);
    }

    public static void Preload(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }
    }
}
