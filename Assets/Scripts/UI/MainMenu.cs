using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{

     public Slider musicSlider;
     public Slider sfxSlider;
    public GameObject settingsPanel;   // ★ NEW

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (musicSlider != null) musicSlider.value = SoundManager.GetMusicVolume();
        if (sfxSlider != null)   sfxSlider.value = SoundManager.GetSfxVolume();
    }

    public void PlayGame()
    {
        GameState.ResetAll();
        SceneManager.LoadScene("Scene1_Home");
    }

    public void QuitGame()
    {
        Application.Quit();
        Debug.Log("Quit");
    }

     public void OnMusicSlider(float v) { SoundManager.SetMusicVolume(v); }
     public void OnSfxSlider(float v)   { SoundManager.SetSfxVolume(v); }

    public void OpenSettings()  { settingsPanel.SetActive(true); }    // ★ NEW
    public void CloseSettings() { settingsPanel.SetActive(false); }   // ★ NEW
    // Update is called once per frame
    void Update()
    {
        
    }
}
