using UnityEngine;

// PBI 10 (Soni): the rules for saving a half-written answer.
// Pure logic with no Unity services, so ReflectionManager uses it and tests can check it offline.
public static class ReflectionDraft
{
    // Returns a copy of the cycle with the draft stored on the question the player is answering.
    // The original cycle is never changed, and the question stays InProgress.
    public static bool TryApply(CheckpointCycleVars cycle, string draftText, out CheckpointCycleVars updated, out string problem)
    {
        updated = null;
        problem = null;

        if (cycle == null || cycle.stage != ReflectionStage.CollectingAnswers)
        {
            problem = "Drafts can only be saved while answering a question.";
            return false;
        }

        int index = cycle.currentQuestionIndex;
        if (cycle.questions == null || index < 0 || index >= cycle.questions.Count ||
            cycle.questions[index].status != QuestionStatus.InProgress)
        {
            problem = "There is no open question to save a draft for.";
            return false;
        }

        string text = draftText ?? "";
        if (text.Length > ResponseValidator.MaxLength)
            text = text.Substring(0, ResponseValidator.MaxLength);

        updated = JsonUtility.FromJson<CheckpointCycleVars>(JsonUtility.ToJson(cycle));
        updated.questions[index].answerText = text;
        return true;
    }
}
