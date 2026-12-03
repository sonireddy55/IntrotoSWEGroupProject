
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Authentication.PlayerAccounts;

public class LogoutController : MonoBehaviour
{
    public void Logout()
    {
        try
        {
            if (UnityServices.State !=
                ServicesInitializationState.Initialized)
            {
                Debug.LogWarning("Unity Services are not ready.");
                return;
            }

            if (!Application.CanStreamedLevelBeLoaded("Login"))
            {
                Debug.LogError("Login scene is not in Build Profiles.");
                return;
            }

            if (AuthenticationService.Instance.IsSignedIn)
            {
                AuthenticationService.Instance.SignOut(true);
            }
            else if (AuthenticationService.Instance.SessionTokenExists)
            {
                AuthenticationService.Instance.ClearSessionToken();
            }

            if (PlayerAccountService.Instance.IsSignedIn)
            {
                PlayerAccountService.Instance.SignOut();
            }

            Time.timeScale = 1f;

            Debug.Log("Player successfully logged out.");

            SceneManager.LoadScene("Login");
        }
        catch (Exception ex)
        {
            Debug.LogError("Logout failed: " + ex.Message);
        }
    }
}

