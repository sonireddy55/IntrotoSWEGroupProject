using System;
using System.Threading.Tasks;
using UnityEngine;
using System.Collections.Generic;

//a cycle represents three questions that culminate in a final reflection response from the user

public class ReflectionManager : MonoBehaviour
{
    //The fixed first 3 questions are set in QuestionBank.json (controlQuestionIds), not here
    [Header("Connections")]

    [SerializeField] private ReflectionAICall feedbackService;
    [SerializeField] private CheckpointCycle saveService;//calls back to the file for the necessary saving/loading functions
    [SerializeField] private ReflectionUIManager reflectionUI;

    [SerializeField] private QuestionBankLogic questionBank;

    [Header("Testing")]
    private string cycleId;
    [SerializeField] private bool enableTestKeys = true;

    private CheckpointCycleVars currentCycle;

    private ReflectionPlayerProgress playerProgress = new ReflectionPlayerProgress();

    private bool isBusy;//true while a save/load is happening
    private bool isActivityOpen;//true while a question is progress or reflection panel is showing

    // Temporary questions until the question bank is ready.- they were placed here

    public bool CanReturnToMainMenu =>
    isActiveAndEnabled && !isBusy && !isActivityOpen;
    public void ReturnToMainMenu()
    {
       if (!CanReturnToMainMenu)
{
    return;
}
        if (!Application.CanStreamedLevelBeLoaded("MainMenu"))
        {
            Debug.LogError("Add MainMenu to active Build profile");
            return;
        }
        isBusy = true;
        try
        {
            reflectionUI.CloseReflection();
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("MainMenu");
        }
        catch (Exception e)
        {
            isBusy = false;
            Debug.LogException(e);
        }
    }
    private void Awake()
    {
        if (saveService == null || reflectionUI == null || questionBank == null || feedbackService == null)
        {
            Debug.LogError(
                "Assign the save service and reflection UI and question bank in the Inspector. Or the AI service");

            enabled = false;
            return;
        }

        // Listen for text submitted through the UI.
        reflectionUI.ResponseSubmitted += SubmitResponse;
        reflectionUI.DraftSaveRequested += SaveDraft;
    }

    private void Start()
    {
        LoadCycleAsync();
    }

    private void OnDestroy()
    {
        if (reflectionUI != null)
        {
            reflectionUI.ResponseSubmitted -= SubmitResponse;
            reflectionUI.DraftSaveRequested -= SaveDraft;
        }
    }

    // Loads saved cycle progress and restores an unfinished screen.
    public async void LoadCycleAsync()
    {
        if (isBusy || isActivityOpen)
            return;

        isBusy = true;
        reflectionUI.SetBusy(true);

        string error = null;

        try
        {
            playerProgress = await saveService.LoadPlayerProgressAsync();
            if (playerProgress.usedQuestionIds == null)
            {
                playerProgress.usedQuestionIds = new List<string>();
            }
            cycleId = $"cycle_{playerProgress.activeCycleNumber:D2}";
            string json = await saveService.LoadReflectionAsync(cycleId, playerProgress.playthroughId);//making sure we load active cycle of question

            CheckpointCycleVars loaded;

            if (json == null)
            {
                loaded = new CheckpointCycleVars
                {
                    cycleId = cycleId
                };
            }
            else
            {   //checks to make sure the cycle is intact
                loaded =
                    JsonUtility.FromJson<CheckpointCycleVars>(json);

                if (loaded == null ||
                    loaded.cycleId != cycleId ||
                    loaded.questions == null ||
                    loaded.questions.Count > 3 ||
                    loaded.currentQuestionIndex < 0 ||
                    loaded.currentQuestionIndex > loaded.questions.Count)
                {
                    throw new InvalidOperationException(
                        "The saved cycle has an unsupported format.");
                }
            }
            currentCycle = loaded;
            // If the player was awaiting feedback from the AI and the game closes, the placeholder feedback is generated
            if (loaded.stage == ReflectionStage.AwaitingFeedback && !string.IsNullOrWhiteSpace(loaded.feedbackCheckpointId))//the last condition checks whether the player has already reached the feedback checkpoint
            {
                CheckpointCycleVars updated = JsonUtility.FromJson<CheckpointCycleVars>(JsonUtility.ToJson(loaded));
                await PrepareFeedbackAsync(updated);
                await SaveCycleAsync(updated);
            }
            //flags to control at what stage of the cycle the game is in, i.e. is the player awaiting feedback, are they answering questions, etc.
            if (currentCycle.stage ==
                ReflectionStage.AwaitingPlayerReflection)
            {
                isActivityOpen = true;
                reflectionUI.ShowFeedback(currentCycle);
            }
            else if (
                currentCycle.stage == ReflectionStage.CollectingAnswers)
            {
                int index = currentCycle.currentQuestionIndex;

                if (index < currentCycle.questions.Count)
                {
                    CheckpointQuestionData question =
                        currentCycle.questions[index];

                    if (question.status == QuestionStatus.InProgress)
                    {
                        isActivityOpen = true;

                        reflectionUI.ShowReflection(
                            question.questionText,
                            question.answerText);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            error = "Could not load progress. Sign in, then press R to retry.";
        }
        finally
        {
            isBusy = false;
            reflectionUI.SetBusy(false);

            if (error != null)
                reflectionUI.ShowError(error);
        }
    }

    // Called by Checkpoint.cs or the T-key test.
    public async void OnCheckpointReached(string checkpointId, int CheckpointCycleNumber)
    {
        if (isBusy || isActivityOpen)
            return;

        if (currentCycle == null)
        {
            reflectionUI.ShowError(
                "Progress is not loaded yet. Press R to retry loading.");
            return;
        }   

        //Don't repeat checkpoints from previous cycles
        if(playerProgress.answeredCheckpointIds.Contains((checkpointId)))
            return;

        int expectedCycleNumber = playerProgress.activeCycleNumber;
        if (currentCycle.stage == ReflectionStage.Completed)
        {
            expectedCycleNumber++;
        }
        if (CheckpointCycleNumber != expectedCycleNumber)
        {
            return;//checking the cycle to make sure questions from cycle 1/2 are not appearing on 3
        }
        //if we are not collecting answers and the current cycle is not yet completed, stop
        if (currentCycle.stage != ReflectionStage.CollectingAnswers && currentCycle.stage != ReflectionStage.Completed)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(checkpointId))
        {
            reflectionUI.ShowError("This checkpoint needs an ID.");
            return;
        }

        // If the checkpoint was already hit, but questions remained unanswerd, reopen it. Otherwise, do nothing.
        CheckpointQuestionData existing =
            currentCycle.questions.Find(
                question => question.checkpointId == checkpointId);

        if (existing != null)
        {
            if (existing.status == QuestionStatus.InProgress)
            {
                isActivityOpen = true;

                reflectionUI.ShowReflection(
                    existing.questionText,
                    existing.answerText);
            }

            return;
        }

        if (currentCycle.stage == ReflectionStage.CollectingAnswers && currentCycle.questions.Count >= 3)//last check is to make sure a fourth question isn't added to the cycle
            return;

        isBusy = true;
        reflectionUI.SetBusy(true);

        string error = null;

        try
        {
            bool startingNewCycle = currentCycle.stage == ReflectionStage.Completed;
            int nextCycleNumber = playerProgress.activeCycleNumber;
            //Copies the cycle data
            CheckpointCycleVars updated;

            if (startingNewCycle)
            {
                nextCycleNumber++;
                updated = new CheckpointCycleVars
                {
                    cycleId = $"cycle_{nextCycleNumber:D2}",
                    stage = ReflectionStage.CollectingAnswers
                };
            }
            else
            {
                updated = JsonUtility.FromJson<CheckpointCycleVars>(JsonUtility.ToJson(currentCycle));
            }
                

            int index = updated.questions.Count;
            //Load question, one that the user has not seen 
            List<string> excludedQuestionIds = new List<string>(playerProgress.usedQuestionIds);

            foreach (CheckpointQuestionData savedQuestion in updated.questions)
            {
                if (!excludedQuestionIds.Contains(savedQuestion.questionId))
                {
                    excludedQuestionIds.Add(savedQuestion.questionId);
                }
            }


            //The first cycle of every playthrough always uses the control questions, in order (set in QuestionBank.json)
            QuestionDefinition selectedQuestion = null;
            if (nextCycleNumber == 1)
            {
                selectedQuestion = questionBank.GetControlQuestion(index);
            }
            // PBI 8/9 (Soni): the first question of every later cycle (the 4th, 7th, ...) follows up on
            // the answers from the cycle that just finished.
            if (selectedQuestion == null && startingNewCycle && index == 0)
            {
                ResponseBranch branch = ResponseBranching.Build(currentCycle, questionBank.GetQuestionById);
                selectedQuestion = questionBank.GetPersonalizedQuestion(excludedQuestionIds, branch);
                if (selectedQuestion != null)
                    Debug.Log($"Personalized question {selectedQuestion.questionId} from topics: {string.Join(", ", branch.RankedTopics())}");
            }
            //Otherwise, or if there are no control questions, pick a random unseen question
            if (selectedQuestion == null)
            {
                bool openingQuestion = nextCycleNumber == 1 && index == 0;
                selectedQuestion = questionBank.GetRandomQuestion(excludedQuestionIds, opening: openingQuestion);
            }
            if (selectedQuestion == null)
            {
                throw new InvalidOperationException("Every question has been used");
            }
            if (excludedQuestionIds.Contains(selectedQuestion.questionId))
            {
                throw new InvalidOperationException("This question has already been used. Check controlQuestionIds in QuestionBank.json");
            }
            
            //Creates a new InProgress question, and only shows said question on screen
            CheckpointQuestionData question = new CheckpointQuestionData
            {
                checkpointId = checkpointId,
                questionId = selectedQuestion.questionId,
                questionText = selectedQuestion.questionText,
                status = QuestionStatus.InProgress,
                shownAtUtc = UtcNow()//set once here, so reopening the question later keeps the original time
            };

    
            updated.questions.Add(question);
            updated.currentQuestionIndex = index;



            await SaveCycleAsync(updated, nextCycleNumber);

            isActivityOpen = true;
            reflectionUI.ShowReflection(question.questionText);//shows question on reflectionUI
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            error = "Could not start the question. Re-enter the checkpoint to retry.";
        }
        finally
        {
            isBusy = false;
            reflectionUI.SetBusy(false);

            if (error != null)
                reflectionUI.ShowError(error);
        }
    }

    public async void OnFeedbackCheckpointReached(string checkpointId, int checkpointCycleNumber)
    {
        if (isBusy || isActivityOpen || currentCycle == null)
        {
            return;
        }
        if (string.IsNullOrWhiteSpace(checkpointId))
        {
            reflectionUI.ShowError("This feedback checkpoint needs an ID");
            return;
        }
        //cycle check
        if (checkpointCycleNumber != playerProgress.activeCycleNumber || currentCycle.stage == ReflectionStage.Completed)
        {
            return;
        }
        if (currentCycle.stage != ReflectionStage.AwaitingFeedback)
        {
            reflectionUI.ShowError("Answer this cycle's three questions");
            return;
        }
        isBusy = true;
        reflectionUI.SetBusy(true);
        string error = null;

        try
        {
            isActivityOpen = true;
            reflectionUI.ShowReflection("Preparing the feedback...");
            CheckpointCycleVars updated = JsonUtility.FromJson<CheckpointCycleVars>(JsonUtility.ToJson(currentCycle));

            //Saving players progress up to this point, before feedback is requested
            updated.feedbackCheckpointId = checkpointId;
            await SaveCycleAsync(updated);

            updated = JsonUtility.FromJson<CheckpointCycleVars>(JsonUtility.ToJson(currentCycle));//prepare a fresh copy to show the user
            await PrepareFeedbackAsync(updated);//we get our feedback back
            await SaveCycleAsync(updated);
            reflectionUI.ShowFeedback(currentCycle);

        }
        catch (Exception x)
        {
            Debug.LogException(x);
            isActivityOpen = false;
            reflectionUI.CloseReflection();
            error = "Could not prepare feedback";
        }
        finally
        {
            isBusy = false;
            reflectionUI.SetBusy(false);
            if (error != null)
            {
                reflectionUI.ShowError(error);
            }
        }
    }


    // Handles both checkpoint answers and the final reflection. 
    private async void SubmitResponse(string answerText)
    {
        if (isBusy || !isActivityOpen || currentCycle == null)
            return;

        if (string.IsNullOrWhiteSpace(answerText))
            return;

        isBusy = true;
        reflectionUI.SetBusy(true);

        string error = null;

        try
        {
            // Keep the original cycle intact if the save fails.
            CheckpointCycleVars updated =
                JsonUtility.FromJson<CheckpointCycleVars>(
                    JsonUtility.ToJson(currentCycle));

            if (updated.stage == ReflectionStage.CollectingAnswers)
            {
                int index = updated.currentQuestionIndex;

                if (index < 0 || index >= updated.questions.Count)
                    throw new InvalidOperationException("Invalid question index.");

                CheckpointQuestionData question = updated.questions[index];

                if (question.status != QuestionStatus.InProgress)
                    throw new InvalidOperationException("Question is not active.");
                //Update question status to answered, update the question index
                question.answerText = answerText.Trim();
                question.status = QuestionStatus.Answered;
                question.answeredAtUtc = UtcNow();

                updated.currentQuestionIndex = index + 1;

                bool allThreeAnswered =
                    updated.questions.Count == 3 &&
                    updated.questions.TrueForAll(
                        item => item.status == QuestionStatus.Answered);

                //This feedback is supposed to be the AI's response
                if (allThreeAnswered)
                    updated.stage = ReflectionStage.AwaitingFeedback;
            }
            //if the submit button is hit after the player submits there reflection, process is complete
            else if (
                updated.stage == ReflectionStage.AwaitingPlayerReflection)
            {
                updated.playerReflectionText = answerText.Trim();
                updated.stage = ReflectionStage.Completed;
                updated.completedAtUtc = UtcNow();
            }
            else
            {
                return;
            }

            await SaveCycleAsync(updated);

            if (currentCycle.stage ==
                ReflectionStage.AwaitingPlayerReflection)
            {
                // After answer three, keep the panel open for reflection.
                reflectionUI.ShowFeedback(currentCycle);
            }
            else
            {
                // After answers one/two, or the final reflection.
                isActivityOpen = false;
                reflectionUI.CloseReflection();

                if (currentCycle.stage == ReflectionStage.Completed)
                    Debug.Log("Reflection cycle completed and saved.");
            }
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            error = "Could not save. Your text is still here; press Submit to retry.";
        }
        finally
        {
            isBusy = false;
            reflectionUI.SetBusy(false);

            if (error != null)
                reflectionUI.ShowError(error);
        }
    }

    // ISO 8601 round-trip format, always UTC (ends in "Z"). JsonUtility can't save DateTime, so we store a string.
    private static string UtcNow() => DateTime.UtcNow.ToString("o");


    private async Task PrepareFeedbackAsync(CheckpointCycleVars cycle)
    {
        ReflectionFeedbackData feedback = await feedbackService.GenerateFeedbackAsync(cycle.questions);

        cycle.AIResponse = feedback.AIresponse;
        cycle.quoteId = feedback.quoteId;
        cycle.quoteText = feedback.quoteText;
        cycle.quoteAttribution = feedback.quotefrom;
        cycle.emotion = feedback.emotion ?? new ReflectionEmotionResult();//filled only by the fallback
        cycle.stage = ReflectionStage.AwaitingPlayerReflection;
    }

    private async Task SaveCycleAsync(CheckpointCycleVars updated, int? newCyclenumber = null)//what actually converts the cycle into a JSON object
    {
        //Work on a copy
        ReflectionPlayerProgress updatedProgress = JsonUtility.FromJson<ReflectionPlayerProgress>(JsonUtility.ToJson(playerProgress));

        if (updatedProgress.usedQuestionIds == null)
        {
            updatedProgress.usedQuestionIds = new List<string>();
        }
        if (newCyclenumber.HasValue)
        {
            updatedProgress.activeCycleNumber = newCyclenumber.Value;
        }
            //Only including questions which have been answered
            foreach (CheckpointQuestionData question in updated.questions)
            {
            if (!updatedProgress.usedQuestionIds.Contains(question.questionId))
            {
                updatedProgress.usedQuestionIds.Add(question.questionId);
            }
                if (question.status == QuestionStatus.Answered && !updatedProgress.answeredCheckpointIds.Contains(question.checkpointId))
            {
                updatedProgress.answeredCheckpointIds.Add(question.checkpointId);
            }
            }
            await saveService.SaveCycleAndPlayerProgressAsync(updated, updatedProgress);

            currentCycle = updated;
            playerProgress = updatedProgress;
            cycleId = updated.cycleId;
        
    }

    // PBI 10 (Soni): manual save. Saves the answer the player has typed but not submitted yet,
    // so it comes back after quitting and reloading (LoadCycleAsync shows the saved answerText).
    public async void SaveDraft(string draftText)
    {
        if (isBusy || !isActivityOpen || currentCycle == null)
            return;

        if (!ReflectionDraft.TryApply(currentCycle, draftText, out CheckpointCycleVars updated, out string problem))
        {
            reflectionUI.ShowNotice(problem);
            return;
        }

        isBusy = true;
        reflectionUI.SetBusy(true);
        string message;

        try
        {
            await SaveCycleAsync(updated);
            message = "Draft saved.";
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            message = "Could not save your draft. Try again.";
        }
        finally
        {
            isBusy = false;
            reflectionUI.SetBusy(false);
        }

        reflectionUI.ShowNotice(message);
    }

    private void Update()
    {
        if (!enableTestKeys || isBusy || isActivityOpen)
            return;

        if (Input.GetKeyDown(KeyCode.R))
        {
            LoadCycleAsync();
        }
    }
}


