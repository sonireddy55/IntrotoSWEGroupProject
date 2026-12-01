using System;
using System.Collections.Generic;

// PBI 8 (Soni): response-based branching structure.
// Reads a finished cycle (its three questions and the player's answers) and decides which
// topics the next prompt should follow up on. PBI 9 uses the result to pick the personalized
// fourth question (the first question of the next cycle).
//
// Three signals, strongest last:
//   1. Topic tags of the questions the player just answered (QuestionBank.json).
//   2. Words in the player's answers that point to a topic (Keywords below).
//   3. The emotion result from Raul's ML model, when it has been filled in: a negative
//      result steers toward support topics, a positive one toward healthy-use topics.
// Plain C#, no Unity services, so it can be tested offline.
[Serializable]
public class ResponseBranch
{
    public string valence = "";                                         // "positive", "neutral", "negative" or "" if unknown
    public Dictionary<string, int> topicWeights = new Dictionary<string, int>();

    public int WeightOf(string topic)
    {
        return topic != null && topicWeights.TryGetValue(topic, out int w) ? w : 0;
    }

    // Topics from strongest to weakest, for logging.
    public List<string> RankedTopics()
    {
        List<string> topics = new List<string>(topicWeights.Keys);
        topics.Sort((a, b) => topicWeights[b] != topicWeights[a]
            ? topicWeights[b].CompareTo(topicWeights[a])
            : string.CompareOrdinal(a, b));
        return topics;
    }
}

public static class ResponseBranching
{
    public const int QuestionTagWeight = 1;
    public const int KeywordWeight = 2;
    public const int EmotionWeight = 3;

    // Topic tag (as used in QuestionBank.json) -> words in an answer that point to it.
    public static readonly Dictionary<string, string[]> Keywords = new Dictionary<string, string[]>
    {
        { "habits",              new[] { "habit", "always", "every day", "automatic", "without thinking", "routine", "hours" } },
        { "mood",                new[] { "sad", "anxious", "stressed", "lonely", "tired", "bored", "happy", "upset", "drained" } },
        { "comparison",          new[] { "compare", "comparing", "jealous", "envy", "better than", "perfect", "everyone else" } },
        { "relationships",       new[] { "friend", "friends", "family", "partner", "people i know" } },
        { "offline_life",        new[] { "outside", "offline", "in person", "hobby", "exercise", "sleep", "school", "work" } },
        { "balance",             new[] { "too much", "waste", "wasted", "balance", "cut back", "less time" } },
        { "boundaries",          new[] { "limit", "turn off", "delete the app", "notifications", "screen time" } },
        { "motivation",          new[] { "boredom", "distract", "escape", "avoid", "procrastinate" } },
        { "self_presentation",   new[] { "post", "posting", "likes", "followers", "selfie", "how i look" } },
        { "content_and_influence", new[] { "influencer", "ads", "algorithm", "videos", "reels", "tiktok", "news" } },
        { "social_expectations", new[] { "pressure", "expected", "fomo", "missing out", "left out", "reply" } },
    };

    // Topics added when the ML emotion result is known.
    public static readonly string[] SupportTopics = { "support", "coping", "balance", "boundaries", "small_steps" };
    public static readonly string[] HealthyUseTopics = { "positive_use", "intentional_use", "values" };

    public static ResponseBranch Build(CheckpointCycleVars cycle, Func<string, QuestionDefinition> findQuestion)
    {
        ResponseBranch branch = new ResponseBranch();
        if (cycle == null || cycle.questions == null)
            return branch;

        foreach (CheckpointQuestionData answered in cycle.questions)
        {
            if (answered == null || answered.status != QuestionStatus.Answered)
                continue;

            QuestionDefinition definition = findQuestion?.Invoke(answered.questionId);
            if (definition?.topicTags != null)
                foreach (string tag in definition.topicTags)
                    Add(branch, tag, QuestionTagWeight);

            string answer = (answered.answerText ?? "").ToLowerInvariant();
            foreach (KeyValuePair<string, string[]> entry in Keywords)
                foreach (string word in entry.Value)
                    if (answer.Contains(word))
                    {
                        Add(branch, entry.Key, KeywordWeight);
                        break; // one hit per topic per answer
                    }
        }

        string valence = cycle.emotion != null ? cycle.emotion.overallValence ?? "" : "";
        branch.valence = valence;
        if (valence == "negative")
            foreach (string topic in SupportTopics) Add(branch, topic, EmotionWeight);
        else if (valence == "positive")
            foreach (string topic in HealthyUseTopics) Add(branch, topic, EmotionWeight);

        return branch;
    }

    private static void Add(ResponseBranch branch, string topic, int weight)
    {
        if (string.IsNullOrWhiteSpace(topic)) return;
        branch.topicWeights.TryGetValue(topic, out int current);
        branch.topicWeights[topic] = current + weight;
    }
}

// PBI 9 (Soni): return the personalized question to Unity.
// Scores every unused question by how well its topic tags match the branch, then picks
// among the best matches. Returns null when nothing matches, so the caller can fall back
// to a random question.
public static class PersonalizedQuestionPicker
{
    public static QuestionDefinition Pick(
        IList<QuestionDefinition> questions,
        ICollection<string> excludedIds,
        ResponseBranch branch,
        Func<int, int> randomIndex)
    {
        if (questions == null || branch == null || branch.topicWeights.Count == 0)
            return null;

        int bestScore = 0;
        List<QuestionDefinition> best = new List<QuestionDefinition>();

        foreach (QuestionDefinition question in questions)
        {
            if (question == null || (excludedIds != null && excludedIds.Contains(question.questionId)))
                continue;

            int score = Score(question, branch);
            if (score <= 0) continue;

            if (score > bestScore)
            {
                bestScore = score;
                best.Clear();
            }
            if (score == bestScore)
                best.Add(question);
        }

        if (best.Count == 0) return null;
        int index = randomIndex != null ? randomIndex(best.Count) : 0;
        if (index < 0 || index >= best.Count) index = 0;
        return best[index];
    }

    public static int Score(QuestionDefinition question, ResponseBranch branch)
    {
        int score = 0;
        if (question?.topicTags == null) return 0;
        foreach (string tag in question.topicTags)
            score += branch.WeightOf(tag);
        return score;
    }
}
