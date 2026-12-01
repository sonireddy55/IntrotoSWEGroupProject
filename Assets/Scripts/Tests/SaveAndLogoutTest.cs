using UnityEngine;

// PBI 10 and PBI 14 (Soni): offline checks that need no sign-in and no Cloud Save.
//   - Draft save: the half-written answer is stored on the open question and survives the same
//     JSON round trip Cloud Save uses. Nothing else about the cycle changes.
//   - Logout: signing out is safe before Unity Services is ready.
// The full quit, restart and load check needs a real account: see the manual steps in the PR notes.
//
// How to run: Mirror > Create Save And Logout Test Scene, press Play, read the Console.
public class SaveAndLogoutTest : MonoBehaviour
{
    private readonly TestReport report = new TestReport("SaveAndLogoutTest");

    private void Start()
    {
        CheckpointCycleVars cycle = TwoQuestionCycle();
        string before = JsonUtility.ToJson(cycle);

        bool ok = ReflectionDraft.TryApply(cycle, "I scroll when I am bored", out var saved, out string problem);
        report.Record("Draft saves on the open question", ok && saved.questions[1].answerText == "I scroll when I am bored", problem ?? "");
        report.Record("Original cycle is not changed", JsonUtility.ToJson(cycle) == before);
        report.Record("Question stays InProgress", saved != null && saved.questions[1].status == QuestionStatus.InProgress);
        report.Record("Question index is unchanged", saved != null && saved.currentQuestionIndex == 1);
        report.Record("Answered question is untouched", saved != null && saved.questions[0].answerText == "First answer" && saved.questions[0].status == QuestionStatus.Answered);

        // Same JSON round trip Cloud Save uses: quit, restart, load.
        CheckpointCycleVars reloaded = JsonUtility.FromJson<CheckpointCycleVars>(JsonUtility.ToJson(saved));
        report.Record("Draft survives save and reload", reloaded.questions[reloaded.currentQuestionIndex].answerText == "I scroll when I am bored");

        report.Record("Empty draft clears the saved text", ReflectionDraft.TryApply(saved, "", out var cleared, out _) && cleared.questions[1].answerText == "");
        report.Record("Null draft is treated as empty", ReflectionDraft.TryApply(cycle, null, out var nulled, out _) && nulled.questions[1].answerText == "");

        ReflectionDraft.TryApply(cycle, new string('a', ResponseValidator.MaxLength + 50), out var longDraft, out _);
        report.Record("Draft is capped at the answer limit", longDraft != null && longDraft.questions[1].answerText.Length == ResponseValidator.MaxLength);

        CheckpointCycleVars waiting = TwoQuestionCycle();
        waiting.stage = ReflectionStage.AwaitingFeedback;
        report.Record("No draft once all questions are answered", !ReflectionDraft.TryApply(waiting, "x", out _, out string why1) && !string.IsNullOrEmpty(why1));

        CheckpointCycleVars none = TwoQuestionCycle();
        none.questions[1].status = QuestionStatus.Answered;
        report.Record("No draft when no question is open", !ReflectionDraft.TryApply(none, "x", out _, out _));
        report.Record("No draft for a missing cycle", !ReflectionDraft.TryApply(null, "x", out _, out _));

        bool threw = false;
        bool result = true;
        try { result = LogoutController.SignOutIfPossible(); }
        catch (System.Exception ex) { threw = true; Debug.LogException(ex); }
        report.Record("Logout is safe before Unity Services is ready", !threw && !result);

        report.Summary();
    }

    private static CheckpointCycleVars TwoQuestionCycle()
    {
        var cycle = new CheckpointCycleVars { cycleId = "cycle_01", stage = ReflectionStage.CollectingAnswers, currentQuestionIndex = 1 };
        cycle.questions.Add(new CheckpointQuestionData { checkpointId = "c1", questionId = "q001", questionText = "Q1", answerText = "First answer", status = QuestionStatus.Answered });
        cycle.questions.Add(new CheckpointQuestionData { checkpointId = "c2", questionId = "q021", questionText = "Q2", status = QuestionStatus.InProgress });
        return cycle;
    }
}
