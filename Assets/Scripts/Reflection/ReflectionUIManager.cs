using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

//changing the file to essentially let reflectionmanager choose the questions, quotes, reflections, and decide what’s next
//this files only job is to display content and send submissions to reflectionmanager

public class ReflectionUIManager : MonoBehaviour
{
    [Header("UI References")]
    public GameObject reflectionPanel;
    public TMP_Text reflectionQuestionText;
    public TMP_InputField reflectionInputField;
    public TMP_Text statusText; //loading/error message.
    public Button submitButton;
    [Header("Player")]
    public PlayerController playerController;

    public event Action<string> ResponseSubmitted;
    // PBI 10: raised when the player asks to save what they have typed so far.
    public event Action<string> DraftSaveRequested;

    private bool isOpen;

    // True while the reflection panel is showing (used by tests).
    public bool IsOpen => isOpen;
    private bool isBusy;// set to true when the game is saving/loading something
    private float previousTimeScale;//restores the previous game speed
  

    private void Awake()
    {
        reflectionPanel.SetActive(false);
    }

    public void ShowReflection(string prompt, string savedAnswer = "")//added savedanswer to save players answer, just incase we want to allow users to repopen questions
    {
        if (!isOpen)
        {
            previousTimeScale = Time.timeScale;//making sure speed of game is preserved

            // Disable player movement while answering
            if (playerController != null)
            {
                playerController.enabled = false;
            }
            // Pause gameplay
            isOpen = true;
            Time.timeScale = 0f;
        }

     
        reflectionQuestionText.text = prompt;
        reflectionInputField.text = savedAnswer;
        reflectionPanel.SetActive(true);

        if (statusText != null)
            statusText.text = "";

        reflectionInputField.Select();
        reflectionInputField.ActivateInputField();
    }
	public void ShowError(string message)
{
    if (statusText != null)
        statusText.text = message;

    Debug.LogWarning(message);
}


    public void ShowFeedback(CheckpointCycleVars cycle)//showing AI feedback, for now, we use dummy variables for testing
    {
        string prompt =
            cycle.AIResponse +
            "\n\n\"" + cycle.quoteText + "\"" +
            "\n— " + cycle.quoteAttribution +
            "\n\nWhat are your thoughts on this response and quote?";

        ShowReflection(prompt, cycle.playerReflectionText);
    }

    // Connect the Submit button's On Click to this method, bc nothing is currently attached there to my knowledge
    public void SubmitReflection()
    {
        if (!isOpen || isBusy)
            return;

        // PBI 6 (Soni): validate the answer before it goes to ReflectionManager.
        // Trims spaces, rejects empty / punctuation-only / over-500-character answers.
        if (!ResponseValidator.Validate(reflectionInputField.text, out string response, out string error))
        {
            ShowError(error);
            return;
        }

        ResponseSubmitted?.Invoke(response);

        //main change from amber's file- ReflectionUImanager does not handle restoring gameplay or resuming the game, reflection manager decides that
    }

    // PBI 10 (Soni): manual save. Connect a Save Draft button's On Click to this method.
    // F5 also works while the panel is open.
    public void SaveDraft()
    {
        if (!isOpen || isBusy)
            return;

        DraftSaveRequested?.Invoke(reflectionInputField.text);
    }

    public void ShowNotice(string message)
    {
        if (statusText != null)
            statusText.text = message;
    }

    private void Update()
    {
        if (isOpen && Input.GetKeyDown(KeyCode.F5))
            SaveDraft();
    }

    public void SetBusy(bool busy)
    {
        isBusy = busy;
        reflectionInputField.interactable = !busy;

        if (submitButton != null)
            submitButton.interactable = !busy;

        if (statusText != null)
            statusText.text = busy ? "Saving..." : "";
    }
    public void CloseReflection()//reflection manager will call this
{
    RestoreGameplay();
    reflectionPanel.SetActive(false);
}

private void RestoreGameplay()
{
    if (!isOpen)
        return;

    isOpen = false;
    Time.timeScale = previousTimeScale;

    if (playerController != null)
        playerController.enabled = true;
}
   

    private void OnDisable()
    {
        RestoreGameplay();
    }
}

