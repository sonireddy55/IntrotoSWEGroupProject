using UnityEngine;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Text;
using Unity.Services.Authentication;
using UnityEngine.Networking;
//I changed Raul's logic for returning the ML program variables
[Serializable]
public class ReflectionFeedbackData
{
    public string AIresponse;
    public string quoteId;
    public string quoteText;
    public string quotefrom;
    //What the ML algorithm read from the player's three answers (overall + per answer)
    //Only filled by the fallback; the backend doesn't send it, so it stays empty for AI feedback
    public ReflectionEmotionResult emotion = new ReflectionEmotionResult();
}

public class ReflectionAICall : MonoBehaviour
{
    [Header("Feedback Backend")]
    [SerializeField]
    private string feedbackUrl = "https://the-mirror-feedback.onrender.com/";

    [Serializable]
    private class QuestionAnswerPayload
    {
        public string questionId;
        public string questionText;
        public string answerText;
    }
    [Serializable]
    private class FeedbackRequestPayload
    {
        public List<QuestionAnswerPayload> questions = new List<QuestionAnswerPayload>();
    }
    //Fallback when the backend fails: the ML algorithm reads the answers on this device and picks a safe quote
    private MLAlgorithm emotionAlgorithm;
    private InferenceEngineEmotionScorer emotionScorer;
    private bool emotionLoadFailed;
    private List<FallbackQuote> fallbackQuotes;

    public async Task<ReflectionFeedbackData> GenerateFeedbackAsync(
        List<CheckpointQuestionData> questions
    )
    {
        if (!AuthenticationService.Instance.IsSignedIn)
        {
            throw new InvalidOperationException("Sign in before requesting feedback");
        }
        if (questions == null || questions.Count != 3)
        {
            throw new InvalidOperationException("AI response needs 3 questions.");
        }
        FeedbackRequestPayload payload = new FeedbackRequestPayload();

        foreach (CheckpointQuestionData question in questions)
        {
            if (question == null || question.status != QuestionStatus.Answered || string.IsNullOrWhiteSpace(question.questionId) || string.IsNullOrWhiteSpace(question.questionText) || string.IsNullOrWhiteSpace(question.answerText))
            {
                throw new InvalidOperationException("All questions must be answered before feedback.");
            }
            payload.questions.Add(new QuestionAnswerPayload
            {
                questionId = question.questionId,
                questionText = question.questionText,
                answerText = question.answerText
            });
        }
        string json = JsonUtility.ToJson(payload);
        byte[] body = Encoding.UTF8.GetBytes(json);

        //Only the backend call is covered by the fallback; the checks above still throw as before
        try
        {
            using (UnityWebRequest request = new UnityWebRequest(
                feedbackUrl,
                UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(body);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader(
                    "Authorization",
                    "Bearer " + AuthenticationService.Instance.AccessToken
                );
                request.SetRequestHeader(
                    "Content-Type", "application/json");
                request.SetRequestHeader(
                    "Accept", "application/json");

                request.timeout = 180;

                await Awaitable.FromAsyncOperation(
                    request.SendWebRequest());

                if (request.result != UnityWebRequest.Result.Success)
                {
                    throw new InvalidOperationException(
                        $"Feedback request failed " +
                        $"(HTTP {request.responseCode}): " +
                        request.downloadHandler.text);
                }

                ReflectionFeedbackData feedback =
                    JsonUtility.FromJson<ReflectionFeedbackData>(
                        request.downloadHandler.text);

                if (feedback == null ||
                    string.IsNullOrWhiteSpace(feedback.AIresponse) ||
                    string.IsNullOrWhiteSpace(feedback.quoteId) ||
                    string.IsNullOrWhiteSpace(feedback.quoteText) ||
                    string.IsNullOrWhiteSpace(feedback.quotefrom))
                {
                    throw new InvalidOperationException(
                        "The backend returned incomplete feedback.");
                }

                Debug.Log("Personalized feedback received.");

                return feedback;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("Feedback backend failed; using the fallback quote instead.");
            Debug.LogException(ex);
            return BuildFallbackFeedback(questions);
        }
    }

    //No AI text is available, so the player gets an honest status line and a quote picked from the answers' valence
    private ReflectionFeedbackData BuildFallbackFeedback(List<CheckpointQuestionData> questions)
    {
        ReflectionEmotionResult emotion = ClassifyAnswers(questions);

        if (fallbackQuotes == null)
        {
            fallbackQuotes = FallbackQuotes.Load();
        }
        FallbackQuote quote = FallbackQuotes.Pick(emotion.overallValence, fallbackQuotes);
        Debug.Log($"Fallback quote '{quote.quoteId}' for valence '{emotion.overallValence}'.");

        return new ReflectionFeedbackData
        {
            AIresponse = FallbackQuotes.StatusLine,
            quoteId = quote.quoteId,
            quoteText = quote.quoteText,
            quotefrom = quote.quotefrom,
            emotion = emotion
        };
    }

    //Scores each answer on its own; any negative answer makes the overall result negative
    private ReflectionEmotionResult ClassifyAnswers(List<CheckpointQuestionData> questions)
    {
        try
        {
            if (emotionAlgorithm == null && !emotionLoadFailed)
            {
                System.Diagnostics.Stopwatch loadTimer = System.Diagnostics.Stopwatch.StartNew();
                emotionAlgorithm = ReflectionMLLoader.Load(out emotionScorer);
                Debug.Log($"Emotion model loaded in {loadTimer.ElapsedMilliseconds} ms.");
            }
            if (emotionAlgorithm != null)
            {
                System.Diagnostics.Stopwatch classifyTimer = System.Diagnostics.Stopwatch.StartNew();
                List<string> answers = questions.ConvertAll(question => question.answerText);
                ReflectionEmotionResult result = emotionAlgorithm.ClassifyAnswers(answers);
                Debug.Log($"Answers classified as '{result.overallValence}' in {classifyTimer.ElapsedMilliseconds} ms.");
                return result;
            }
        }
        catch (Exception ex)
        {
            emotionLoadFailed = emotionAlgorithm == null;
            Debug.LogException(ex);
        }

        //Fail-safe: if the model can't run, don't guess; mark it unknown so the safe quote is used
        return new ReflectionEmotionResult { overallValence = FallbackQuotes.UnknownValence };
    }

    private void OnDestroy()
    {
        emotionScorer?.Dispose();
    }
}
