using UnityEngine;

public class SceneMusic : MonoBehaviour
{
    public AudioClip song;

    void Start()
    {
        SoundManager.PlayMusic(song);
    }
}
