using System;
using System.Collections.Generic;
using UnityEngine;

// PBI 11 and 12 (Soni): connect the admin screen to the stored reflection content.
// The game's content lives in two files:
//   - Assets/Scripts/Checkpoints/QuestionBank.json (reflection questions, read by QuestionBankLogic)
//   - backend/quotes.json (quotes, read by the feedback backend)
// This class loads both, gives the admin view (counts and lists), and runs add / edit / delete
// with the same rules QuestionBankLogic and the backend enforce, then writes the files back.
// Plain C#: the editor window (Mirror > Admin Content) uses it, and tests run it offline.

[Serializable]
public class QuestionBankFile
{
    // Same fields as QuestionBank.json, so saving never drops the team's notes.
    public string controlQuestionIdsNote = "";
    public List<string> controlQuestionIds = new List<string>();
    public List<string> controlQuestionIdsAfterMeeting = new List<string>();
    public List<QuestionDefinition> questions = new List<QuestionDefinition>();
}

[Serializable]
public class QuoteDefinition
{
    public string quoteId;
    public string quoteText;
    public string quotefrom;
}

[Serializable]
public class QuoteFile
{
    public List<QuoteDefinition> quotes = new List<QuoteDefinition>();
}

public class AdminContentStore
{
    public QuestionBankFile Bank { get; private set; } = new QuestionBankFile();
    public List<QuoteDefinition> Quotes { get; private set; } = new List<QuoteDefinition>();

    // ---------- Load and save ----------

    public void LoadQuestions(string json)
    {
        QuestionBankFile bank = JsonUtility.FromJson<QuestionBankFile>(json);
        if (bank == null || bank.questions == null)
            throw new InvalidOperationException("QuestionBank.json is not formatted correctly.");
        if (bank.controlQuestionIds == null) bank.controlQuestionIds = new List<string>();
        if (bank.controlQuestionIdsAfterMeeting == null) bank.controlQuestionIdsAfterMeeting = new List<string>();
        foreach (QuestionDefinition q in bank.questions)
            if (q.topicTags == null) q.topicTags = new List<string>();
        Bank = bank;
    }

    // quotes.json is a plain JSON array, which JsonUtility can't read on its own, so wrap it.
    public void LoadQuotes(string json)
    {
        QuoteFile file = JsonUtility.FromJson<QuoteFile>("{\"quotes\":" + json + "}");
        if (file == null || file.quotes == null)
            throw new InvalidOperationException("quotes.json is not formatted correctly.");
        Quotes = file.quotes;
    }

    public string QuestionsToJson()
    {
        return JsonUtility.ToJson(Bank, true);
    }

    public string QuotesToJson()
    {
        string wrapped = JsonUtility.ToJson(new QuoteFile { quotes = Quotes }, true);
        int start = wrapped.IndexOf('[');
        int end = wrapped.LastIndexOf(']');
        return wrapped.Substring(start, end - start + 1);
    }

    // ---------- PBI 11: view the stored content ----------

    public int QuestionCount => Bank.questions.Count;
    public int QuoteCount => Quotes.Count;

    // How many questions use each topic tag, so the admin can see which topics are thin.
    public SortedDictionary<string, int> QuestionsPerTopic()
    {
        SortedDictionary<string, int> counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (QuestionDefinition q in Bank.questions)
            foreach (string tag in q.topicTags)
            {
                counts.TryGetValue(tag, out int n);
                counts[tag] = n + 1;
            }
        return counts;
    }

    public List<QuestionDefinition> FindQuestions(string search)
    {
        if (string.IsNullOrWhiteSpace(search)) return new List<QuestionDefinition>(Bank.questions);
        string s = search.Trim().ToLowerInvariant();
        return Bank.questions.FindAll(q =>
            q.questionId.ToLowerInvariant().Contains(s) ||
            q.questionText.ToLowerInvariant().Contains(s) ||
            q.topicTags.Exists(t => t.ToLowerInvariant().Contains(s)));
    }

    public bool IsControlQuestion(string questionId)
    {
        return Bank.controlQuestionIds.Contains(questionId);
    }

    // ---------- PBI 12: add, edit, delete questions ----------

    public string NextQuestionId()
    {
        int max = 0;
        foreach (QuestionDefinition q in Bank.questions)
            if (q.questionId.Length > 1 && q.questionId[0] == 'q' && int.TryParse(q.questionId.Substring(1), out int n))
                max = Math.Max(max, n);
        return "q" + (max + 1).ToString("D3");
    }

    public bool AddQuestion(string text, IEnumerable<string> tags, bool isOpening, out string idOrError)
    {
        if (!CheckQuestionText(text, out idOrError)) return false;
        List<string> cleanTags = CleanTags(tags);
        if (cleanTags.Count == 0) { idOrError = "Give the question at least one topic tag."; return false; }

        string id = NextQuestionId();
        Bank.questions.Add(new QuestionDefinition { questionId = id, questionText = text.Trim(), topicTags = cleanTags, isOpeningQuestion = isOpening });
        idOrError = id;
        return true;
    }

    public bool EditQuestion(string questionId, string text, IEnumerable<string> tags, bool isOpening, out string error)
    {
        QuestionDefinition q = Bank.questions.Find(x => x.questionId == questionId);
        if (q == null) { error = "No question with ID " + questionId + "."; return false; }
        if (!CheckQuestionText(text, out error)) return false;
        List<string> cleanTags = CleanTags(tags);
        if (cleanTags.Count == 0) { error = "Give the question at least one topic tag."; return false; }

        q.questionText = text.Trim();
        q.topicTags = cleanTags;
        q.isOpeningQuestion = isOpening;
        error = null;
        return true;
    }

    public bool DeleteQuestion(string questionId, out string error)
    {
        if (IsControlQuestion(questionId))
        {
            error = questionId + " is one of the fixed first three questions. Change controlQuestionIds first.";
            return false;
        }
        int removed = Bank.questions.RemoveAll(x => x.questionId == questionId);
        error = removed == 0 ? "No question with ID " + questionId + "." : null;
        return removed > 0;
    }

    // ---------- PBI 12: add, edit, delete quotes ----------

    public bool AddQuote(string quoteId, string text, string attribution, out string error)
    {
        if (string.IsNullOrWhiteSpace(quoteId)) { error = "Give the quote an ID."; return false; }
        if (Quotes.Exists(x => x.quoteId == quoteId.Trim())) { error = "A quote with ID " + quoteId.Trim() + " already exists."; return false; }
        if (!CheckQuote(text, attribution, out error)) return false;
        Quotes.Add(new QuoteDefinition { quoteId = quoteId.Trim(), quoteText = text.Trim(), quotefrom = attribution.Trim() });
        return true;
    }

    public bool EditQuote(string quoteId, string text, string attribution, out string error)
    {
        QuoteDefinition q = Quotes.Find(x => x.quoteId == quoteId);
        if (q == null) { error = "No quote with ID " + quoteId + "."; return false; }
        if (!CheckQuote(text, attribution, out error)) return false;
        q.quoteText = text.Trim();
        q.quotefrom = attribution.Trim();
        return true;
    }

    public bool DeleteQuote(string quoteId, out string error)
    {
        if (Quotes.Count <= 1) { error = "Keep at least one quote: the backend needs one to choose from."; return false; }
        int removed = Quotes.RemoveAll(x => x.quoteId == quoteId);
        error = removed == 0 ? "No quote with ID " + quoteId + "." : null;
        return removed > 0;
    }

    // ---------- Rules ----------

    private bool CheckQuestionText(string text, out string error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(text)) { error = "Question text can't be empty."; return false; }
        if (text.Trim().Length > 1000) { error = "Keep questions under 1000 characters (the backend's limit)."; return false; }
        return true;
    }

    private static bool CheckQuote(string text, string attribution, out string error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(text)) { error = "Quote text can't be empty."; return false; }
        if (string.IsNullOrWhiteSpace(attribution)) { error = "Say who the quote is from."; return false; }
        return true;
    }

    public static List<string> CleanTags(IEnumerable<string> tags)
    {
        List<string> clean = new List<string>();
        if (tags == null) return clean;
        foreach (string tag in tags)
        {
            if (string.IsNullOrWhiteSpace(tag)) continue;
            string t = tag.Trim().ToLowerInvariant().Replace(' ', '_');
            if (!clean.Contains(t)) clean.Add(t);
        }
        return clean;
    }
}
