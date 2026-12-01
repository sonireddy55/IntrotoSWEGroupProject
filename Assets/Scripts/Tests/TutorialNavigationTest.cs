using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// PBI 15 (Soni): test tutorial navigation.
// Opens MainMenu, presses the tutorial button, checks the tutorial screen opens with its
// instructions, then presses its back button and checks MainMenu comes back.
// Works whether the tutorial is its own scene or a panel inside MainMenu.
// Until the tutorial screen is built (Amber's PBI 15 tasks) this reports FAIL with the reason.
//
// How to run: add this to an empty GameObject in an empty scene, press Play, read the Console.
// Button names are matched by the words below; change them in the Inspector if needed.
public class TutorialNavigationTest : MonoBehaviour
{
    [SerializeField] private string mainMenuScene = "MainMenu";
    [SerializeField] private string[] openWords = { "tutorial", "instructions", "howtoplay", "how to play" };
    [SerializeField] private string[] backWords = { "back", "return", "close", "mainmenu", "main menu" };
    [SerializeField] private string[] mustExplain = { "jump", "checkpoint" };

    private readonly TestReport report = new TestReport("TutorialNavigationTest");

    private IEnumerator Start()
    {
        Application.runInBackground = true;
        DontDestroyOnLoad(gameObject);

        if (!Application.CanStreamedLevelBeLoaded(mainMenuScene))
        {
            report.Record("MainMenu is in the build scene list", false);
            report.Summary();
            yield break;
        }
        SceneManager.LoadScene(mainMenuScene);
        yield return null;
        yield return new WaitForSecondsRealtime(0.3f);

        Button open = FindButton(openWords);
        report.Record("Main menu has a tutorial button", open != null, "no active button named like: " + string.Join(", ", openWords));
        if (open == null) { report.Summary(); yield break; }

        string sceneBefore = SceneManager.GetActiveScene().name;
        open.onClick.Invoke();
        yield return null;
        yield return new WaitForSecondsRealtime(0.5f);

        string text = AllVisibleText().ToLowerInvariant();
        bool changedScene = SceneManager.GetActiveScene().name != sceneBefore;
        report.Record("Tutorial button opens the tutorial", changedScene || text.Contains("tutorial") || text.Contains("how to play"),
            "still on " + SceneManager.GetActiveScene().name + " with no tutorial text");
        foreach (string word in mustExplain)
            report.Record($"Tutorial explains '{word}'", text.Contains(word));

        Button back = FindButton(backWords);
        report.Record("Tutorial has a back button", back != null, "no active button named like: " + string.Join(", ", backWords));
        if (back != null)
        {
            back.onClick.Invoke();
            yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            report.Record("Back button returns to the main menu",
                SceneManager.GetActiveScene().name == mainMenuScene && FindButton(openWords) != null);
        }

        report.Summary();
    }

    private static Button FindButton(string[] words)
    {
        foreach (Button b in FindObjectsByType<Button>(FindObjectsSortMode.None))
        {
            if (!b.isActiveAndEnabled || !b.interactable) continue;
            string name = b.name.ToLowerInvariant().Replace("_", " ");
            string label = LabelOf(b).ToLowerInvariant();
            foreach (string w in words)
                if (name.Contains(w) || name.Replace(" ", "").Contains(w.Replace(" ", "")) || label.Contains(w))
                    return b;
        }
        return null;
    }

    private static string LabelOf(Button b)
    {
        TMPro.TMP_Text tmp = b.GetComponentInChildren<TMPro.TMP_Text>();
        if (tmp != null) return tmp.text;
        Text legacy = b.GetComponentInChildren<Text>();
        return legacy != null ? legacy.text : "";
    }

    private static string AllVisibleText()
    {
        var sb = new System.Text.StringBuilder();
        foreach (TMPro.TMP_Text t in FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None))
            if (t.isActiveAndEnabled) sb.Append(t.text).Append(' ');
        foreach (Text t in FindObjectsByType<Text>(FindObjectsSortMode.None))
            if (t.isActiveAndEnabled) sb.Append(t.text).Append(' ');
        return sb.ToString();
    }
}
