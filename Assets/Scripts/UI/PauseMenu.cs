using UnityEngine;                    // ★ NEW
using UnityEngine.InputSystem;        // ★ NEW
using UnityEngine.SceneManagement;    // ★ NEW
using UnityEngine.UI;                 // ★ NEW

// ★ NEW: Esc pauses the game and shows this menu.
public class PauseMenu : MonoBehaviour                       // ★ NEW
{                                                            // ★ NEW
    public GameObject pausePanel;     // ★ NEW: Resume / Settings / Main Menu
    public GameObject settingsPanel;  // ★ NEW: the two volume sliders + Back
    public Slider musicSlider;        // ★ NEW
    public Slider sfxSlider;          // ★ NEW
    bool paused;                      // ★ NEW: true while the game is paused
    bool quitting;                    // ★ NEW: true once Main Menu was clicked

    void Start()                                                     // ★ NEW
    {                                                                // ★ NEW
        // Hide both panels when the scene starts.
        pausePanel.SetActive(false);                                 // ★ NEW
        settingsPanel.SetActive(false);                              // ★ NEW
        // Show the saved volumes on the sliders.
        musicSlider.value = SoundManager.GetMusicVolume();           // ★ NEW
        sfxSlider.value = SoundManager.GetSfxVolume();               // ★ NEW
    }                                                                // ★ NEW

    void Update()                                                    // ★ NEW
    {                                                                // ★ NEW
        // Esc switches between paused and playing.
        if (quitting) return;             // ★ NEW: no pausing while we wipe to the main menu
        if (Keyboard.current.escapeKey.wasPressedThisFrame)          // ★ NEW
        {                                                            // ★ NEW
            if (paused) Resume();                                    // ★ NEW
            else Pause();                                            // ★ NEW
        }                                                            // ★ NEW
    }                                                                // ★ NEW

    public void Pause()                                              // ★ NEW
    {                                                                // ★ NEW
        paused = true;                                               // ★ NEW
        Time.timeScale = 0f;              // ★ NEW: freeze the game
        pausePanel.SetActive(true);                                  // ★ NEW
        Cursor.lockState = CursorLockMode.None;  // ★ NEW: free the mouse so we can click buttons
        Cursor.visible = true;                                       // ★ NEW
    }                                                                // ★ NEW

    public void Resume()                                             // ★ NEW
    {                                                                // ★ NEW
        paused = false;                                              // ★ NEW
        Time.timeScale = 1f;              // ★ NEW: unfreeze the game
        pausePanel.SetActive(false);                                 // ★ NEW
        settingsPanel.SetActive(false);                              // ★ NEW
        Cursor.lockState = CursorLockMode.Locked;  // ★ NEW: give the mouse back to the camera
        Cursor.visible = false;                                      // ★ NEW
    }                                                                // ★ NEW

    public void OpenSettings()                                       // ★ NEW
    {                                                                // ★ NEW
        pausePanel.SetActive(false);                                 // ★ NEW
        settingsPanel.SetActive(true);                               // ★ NEW
    }                                                                // ★ NEW

    public void CloseSettings()                                      // ★ NEW
    {                                                                // ★ NEW
        settingsPanel.SetActive(false);                              // ★ NEW
        pausePanel.SetActive(true);                                  // ★ NEW
    }                                                                // ★ NEW

    // The sliders call these when they move.
    public void OnMusicSlider(float v) { SoundManager.SetMusicVolume(v); }  // ★ NEW
    public void OnSfxSlider(float v)   { SoundManager.SetSfxVolume(v); }    // ★ NEW

    public void QuitToMenu()                                         // ★ NEW
    {                                                                // ★ NEW
        Time.timeScale = 1f;              // ★ NEW: FIRST, or the menu would load frozen
        quitting = true;                  // ★ NEW: Esc does nothing from now on
        paused = false;                                              // ★ NEW
        pausePanel.SetActive(false);      // ★ NEW: hide the menus before the wipe starts
        settingsPanel.SetActive(false);                              // ★ NEW
        SceneFader.FadeToScene("Main Menu", "");  // ★ CHANGED: iris wipe instead of SceneManager.LoadScene
    }                                                                // ★ NEW
}                                                                    // ★ NEW
