using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    public void PlayGame()
    {
        SceneManager.LoadSceneAsync("scena_testowa_1");
    }

    public void Settings()
    {
        SceneManager.LoadSceneAsync("Options");
    }

    public void Exit()
    {
        Application.Quit();
    }

    public void Back()
    {
        SceneManager.LoadSceneAsync("Main_Menu");
    }
        public void Credits()
    {
        SceneManager.LoadSceneAsync("Credits");
    }

}
