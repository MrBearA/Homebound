using System.Collections;
using UnityEngine;

public class SoundManager : MonoBehaviour
{
    static SoundManager instance;
    AudioSource music;
    AudioSource sfx; 
    public float musicVolume = 0.35f;

    static SoundManager Get()
    {
        if (instance == null)
        {
            GameObject go = new GameObject("SoundManager");
            instance = go.AddComponent<SoundManager>();
            DontDestroyOnLoad(go);
            instance.musicVolume = PlayerPrefs.GetFloat("musicVolume", instance.musicVolume);
            instance.music = go.AddComponent<AudioSource>();
            instance.music.loop = true;
            instance.music.volume = instance.musicVolume;
            instance.sfx = go.AddComponent<AudioSource>();
            instance.sfx.volume = PlayerPrefs.GetFloat("sfxVolume", 1f);
        }
        return instance;
    }

    public static float GetMusicVolume()
    {
        return Get().musicVolume;
    }
    
    public static float GetSfxVolume()
    {
        return Get().sfx.volume;
    }

    public static AudioClip CurrentMusic() { return Get().music.clip; }   // ★ NEW

    public static void SetMusicVolume(float v)
    {
        SoundManager sm = Get();
        sm.musicVolume = v;
        sm.music.volume = v;
        PlayerPrefs.SetFloat("musicVolume", v);
    }

    public static void SetSfxVolume(float v)
    {
        SoundManager sm = Get();
        sm.sfx.volume = v;
        PlayerPrefs.SetFloat("sfxVolume", v);
    }

    public static void PlaySfx(AudioClip clip, float volume = 1f)
    {
        if (clip == null) return;
        SoundManager sm = Get();
        sm.sfx.pitch = Random.Range(0.95f, 1.05f);
        sm.sfx.PlayOneShot(clip, volume);
    }

    public static void PlayMusic(AudioClip clip)
    {
        SoundManager sm = Get();
        if(sm.music.clip == clip) return;
        sm.StopAllCoroutines();
        sm.StartCoroutine(sm.SwapMusic(clip));
    }

    IEnumerator SwapMusic(AudioClip clip)
    {
        float start = music.volume;
        for(float t = 0f; t < 1f; t += Time.unscaledDeltaTime)
        {
            music.volume = Mathf.Lerp(start, 0f, t);
            yield return null;
        }
        music.clip = clip;
        music.Play();
        for(float t = 0f; t < 1f; t += Time.unscaledDeltaTime)
        {
            music.volume = Mathf.Lerp(0f, musicVolume, t);
            yield return null;
        }
        music.volume = musicVolume;
    }
}
