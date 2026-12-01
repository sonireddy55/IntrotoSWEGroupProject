using System.Collections.Generic;
using UnityEngine;

// PBI 8, 9, 11, 12 (Soni): offline checks, no sign-in or backend needed.
//   - Branching reads question topics, answer words and the ML emotion result.
//   - The personalized question follows those topics and never repeats a used question.
//   - Admin content: load, view, add, edit, delete, and save back without losing fields.
// How to run: add this to an empty GameObject, assign QuestionBank.json, press Play, read the Console.
public class PersonalizationAndAdminTest : MonoBehaviour
{
    [SerializeField] private TextAsset questionBankJson;

    private readonly TestReport report = new TestReport("PersonalizationAndAdminTest");

    private void Start()
    {
        Branching();
        Picking();
        Admin();
        if (questionBankJson != null) RealBank(questionBankJson.text);
        report.Summary();
    }

    // ---------- PBI 8 ----------
    private void Branching()
    {
        var bank = SmallBank();
        CheckpointCycleVars cycle = FinishedCycle("I compare myself to influencers", "I feel drained and sad", "Mostly at night");

        ResponseBranch b = ResponseBranching.Build(cycle, id => bank.Find(q => q.questionId == id));
        report.Record("Branch counts the answered questions' topics", b.WeightOf("mood") >= ResponseBranching.QuestionTagWeight);
        report.Record("Answer words add topics (compare -> comparison)", b.WeightOf("comparison") >= ResponseBranching.KeywordWeight);
        report.Record("Answer words add topics (influencers -> content_and_influence)", b.WeightOf("content_and_influence") >= ResponseBranching.KeywordWeight);
        report.Record("No emotion result: no support topics", b.WeightOf("support") == 0 && b.valence == "");

        cycle.emotion = new ReflectionEmotionResult { overallValence = "negative" };
        ResponseBranch neg = ResponseBranching.Build(cycle, id => bank.Find(q => q.questionId == id));
        report.Record("Negative emotion steers toward support topics", neg.WeightOf("support") == ResponseBranching.EmotionWeight && neg.valence == "negative");

        cycle.emotion = new ReflectionEmotionResult { overallValence = "positive" };
        ResponseBranch pos = ResponseBranching.Build(cycle, id => bank.Find(q => q.questionId == id));
        report.Record("Positive emotion steers toward healthy-use topics", pos.WeightOf("intentional_use") == ResponseBranching.EmotionWeight && pos.WeightOf("support") == 0);

        CheckpointCycleVars unanswered = FinishedCycle("I compare a lot", "x", "y");
        unanswered.questions[0].status = QuestionStatus.InProgress;
        ResponseBranch partial = ResponseBranching.Build(unanswered, id => bank.Find(q => q.questionId == id));
        report.Record("Unanswered questions are ignored", partial.WeightOf("comparison") == 0);
        report.Record("Missing cycle gives an empty branch", ResponseBranching.Build(null, null).topicWeights.Count == 0);
    }

    // ---------- PBI 9 ----------
    private void Picking()
    {
        var bank = SmallBank();
        var branch = new ResponseBranch();
        branch.topicWeights["support"] = 3;
        branch.topicWeights["comparison"] = 2;

        QuestionDefinition pick = PersonalizedQuestionPicker.Pick(bank, new List<string>(), branch, n => 0);
        report.Record("Picks the best-matching question", pick != null && pick.questionId == "q050", pick?.questionId ?? "null");

        pick = PersonalizedQuestionPicker.Pick(bank, new List<string> { "q050" }, branch, n => 0);
        report.Record("Never repeats a used question", pick != null && pick.questionId == "q040", pick?.questionId ?? "null");

        pick = PersonalizedQuestionPicker.Pick(bank, new List<string> { "q050", "q040" }, branch, n => 0);
        report.Record("No match returns null (caller uses a random question)", pick == null, pick?.questionId ?? "null");

        report.Record("Empty branch returns null", PersonalizedQuestionPicker.Pick(bank, null, new ResponseBranch(), n => 0) == null);

        var tie = new ResponseBranch(); tie.topicWeights["mood"] = 1;
        QuestionDefinition second = PersonalizedQuestionPicker.Pick(bank, null, tie, n => n - 1);
        QuestionDefinition first = PersonalizedQuestionPicker.Pick(bank, null, tie, n => 0);
        report.Record("Ties are broken at random among the best", first != null && second != null && first.questionId != second.questionId);
    }

    // ---------- PBI 11 and 12 ----------
    private void Admin()
    {
        var store = new AdminContentStore();
        store.LoadQuestions("{\"controlQuestionIdsNote\":\"keep me\",\"controlQuestionIds\":[\"q001\"],\"controlQuestionIdsAfterMeeting\":[\"q002\"],\"questions\":[" +
            "{\"questionId\":\"q001\",\"questionText\":\"A?\",\"topicTags\":[\"mood\"],\"isOpeningQuestion\":true}," +
            "{\"questionId\":\"q002\",\"questionText\":\"B?\",\"topicTags\":[\"mood\",\"habits\"],\"isOpeningQuestion\":false}]}");
        store.LoadQuotes("[{\"quoteId\":\"time\",\"quoteText\":\"T\",\"quotefrom\":\"Us\"},{\"quoteId\":\"rest\",\"quoteText\":\"R\",\"quotefrom\":\"Us\"}]");

        report.Record("View: counts questions and quotes", store.QuestionCount == 2 && store.QuoteCount == 2);
        var perTopic = store.QuestionsPerTopic();
        report.Record("View: questions per topic", perTopic["mood"] == 2 && perTopic["habits"] == 1);
        report.Record("View: search by text or tag", store.FindQuestions("habits").Count == 1 && store.FindQuestions("").Count == 2);

        bool added = store.AddQuestion("  What do you open first in the morning?  ", new[] { "Habits", " morning ", "habits", "" }, false, out string newId);
        report.Record("Add question gets the next ID", added && newId == "q003", newId);
        QuestionDefinition q3 = store.Bank.questions.Find(q => q.questionId == "q003");
        report.Record("Add question trims text and cleans tags", q3 != null && q3.questionText == "What do you open first in the morning?" && string.Join(",", q3.topicTags) == "habits,morning");
        report.Record("Add rejects empty text", !store.AddQuestion("  ", new[] { "mood" }, false, out _));
        report.Record("Add rejects no tags", !store.AddQuestion("C?", new string[0], false, out _));

        report.Record("Edit question", store.EditQuestion("q002", "B2?", new[] { "balance" }, true, out _) && store.Bank.questions[1].questionText == "B2?" && store.Bank.questions[1].isOpeningQuestion);
        report.Record("Edit unknown ID fails", !store.EditQuestion("q999", "x", new[] { "a" }, false, out _));
        report.Record("Cannot delete a fixed first question", !store.DeleteQuestion("q001", out string why) && why.Contains("fixed"));
        report.Record("Delete question", store.DeleteQuestion("q002", out _) && store.QuestionCount == 2);

        report.Record("Add quote", store.AddQuote("focus", "F", "Us", out _) && store.QuoteCount == 3);
        report.Record("Add quote rejects duplicate ID", !store.AddQuote("time", "X", "Us", out _));
        report.Record("Add quote needs attribution", !store.AddQuote("new", "X", " ", out _));
        report.Record("Edit quote", store.EditQuote("rest", "R2", "Them", out _) && store.Quotes.Find(x => x.quoteId == "rest").quotefrom == "Them");
        report.Record("Delete quote", store.DeleteQuote("focus", out _) && store.QuoteCount == 2);

        var reloaded = new AdminContentStore();
        reloaded.LoadQuestions(store.QuestionsToJson());
        reloaded.LoadQuotes(store.QuotesToJson());
        report.Record("Save keeps the team's notes and lists", reloaded.Bank.controlQuestionIdsNote == "keep me" && reloaded.Bank.controlQuestionIdsAfterMeeting[0] == "q002");
        report.Record("Save and reload keeps every change", reloaded.QuestionCount == 2 && reloaded.Bank.questions[1].questionId == "q003" && reloaded.QuoteCount == 2 && reloaded.Quotes[1].quoteText == "R2");
        report.Record("quotes.json stays a plain array", store.QuotesToJson().TrimStart().StartsWith("["));

        var single = new AdminContentStore();
        single.LoadQuotes("[{\"quoteId\":\"only\",\"quoteText\":\"O\",\"quotefrom\":\"Us\"}]");
        report.Record("Cannot delete the last quote", !single.DeleteQuote("only", out _));
    }

    private void RealBank(string json)
    {
        var store = new AdminContentStore();
        store.LoadQuestions(json);
        var again = new AdminContentStore();
        again.LoadQuestions(store.QuestionsToJson());
        report.Record("Real QuestionBank.json loads and saves without losing questions",
            store.QuestionCount > 0 && again.QuestionCount == store.QuestionCount &&
            again.Bank.controlQuestionIds.Count == store.Bank.controlQuestionIds.Count);
    }

    private static List<QuestionDefinition> SmallBank()
    {
        return new List<QuestionDefinition>
        {
            Q("q021", "mood", "anticipation"), Q("q022", "mood", "after_scrolling"), Q("q013", "habits", "time"),
            Q("q040", "comparison", "self_worth"), Q("q050", "support", "comparison"), Q("q060", "privacy"),
        };
    }

    private static QuestionDefinition Q(string id, params string[] tags)
    {
        return new QuestionDefinition { questionId = id, questionText = id + "?", topicTags = new List<string>(tags) };
    }

    private static CheckpointCycleVars FinishedCycle(string a1, string a2, string a3)
    {
        var c = new CheckpointCycleVars { cycleId = "cycle_01", stage = ReflectionStage.Completed };
        string[] ids = { "q021", "q022", "q013" };
        string[] answers = { a1, a2, a3 };
        for (int i = 0; i < 3; i++)
            c.questions.Add(new CheckpointQuestionData { questionId = ids[i], answerText = answers[i], status = QuestionStatus.Answered });
        return c;
    }
}
