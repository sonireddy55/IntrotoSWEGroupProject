using Unity.Services.Authentication;
using Unity.Services.Authentication.PlayerAccounts;
using Unity.Services.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

// PBI 14 (Soni): log out.
// Signs the player out of Unity Authentication and Player Accounts, clears the cached session,
// then returns to the Login scene. Before this, the Logout button only loaded the Login scene
// and left the player signed in.
//
// Put this on the SceneManager object in the MainMenu scene and point the Logout button's
// On Click at LogoutController.Logout (Mirror > Wire Logout Button does it for you).
public class LogoutController : MonoBehaviour
{
    [Tooltip("Exact scene name to load after logging out. Must be in the Build Profiles scene list.")]
    [SerializeField] private string loginSceneName = "Login";

    // Returns true if a player was signed in and is now signed out.
    // Safe to call when Unity Services is not ready or nobody is signed in.
    public static bool SignOutIfPossible()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
            return false;

        bool wasSignedIn = AuthenticationService.Instance.IsSignedIn;

        if (wasSignedIn)
            AuthenticationService.Instance.SignOut(true); // true also clears the cached session token

        if (PlayerAccountService.Instance.IsSignedIn)
            PlayerAccountService.Instance.SignOut();

        return wasSignedIn;
    }

    // Button On Click target.
    public void Logout()
    {
        bool signedOut = SignOutIfPossible();
        Debug.Log(signedOut ? "LogoutController: player signed out." : "LogoutController: nobody was signed in.");

        Time.timeScale = 1f;

        if (!Application.CanStreamedLevelBeLoaded(loginSceneName))
        {
            Debug.LogError($"LogoutController: scene '{loginSceneName}' is not in File > Build Profiles scene list.");
            return;
        }
        SceneManager.LoadScene(loginSceneName);
    }
}
