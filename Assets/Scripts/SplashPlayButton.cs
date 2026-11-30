using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Loads the Play_Game scene when the splash screen play button is clicked.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class SplashPlayButton : MonoBehaviour
{
    private const string PlaySceneName = "Play_Game";

    public void LoadPlayGame()
    {
        SceneManager.LoadScene(PlaySceneName);
    }
}
