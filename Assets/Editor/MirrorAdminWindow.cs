using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// PBI 11 and 12 (Soni): Mirror > Admin Content.
// Admin view of the reflection questions and quotes, with add / edit / delete, connected to
// the files the game and backend read (through AdminContentStore).
// Only people with the Unity project open can use it, which keeps it to the team.
// Quote changes reach players after the feedback backend is redeployed.
public class MirrorAdminWindow : EditorWindow
{
    private const string QuestionPath = "Assets/Scripts/Checkpoints/QuestionBank.json";
    private static string QuotePath => Path.Combine(Path.GetDirectoryName(Application.dataPath), "backend", "quotes.json");

    private readonly AdminContentStore store = new AdminContentStore();
    private bool loaded;
    private int tab;
    private string search = "";
    private Vector2 scroll;
    private string status = "";

    // Form fields
    private string editId = "";
    private string formText = "";
    private string formTags = "";
    private bool formOpening;
    private string formQuoteId = "";
    private string formAttribution = "The Mirror — original in-game quote";

    [MenuItem("Mirror/Admin Content")]
    public static void Open() => GetWindow<MirrorAdminWindow>("Mirror Admin");

    private void OnEnable() => Load();

    private void Load()
    {
        try
        {
            store.LoadQuestions(File.ReadAllText(QuestionPath));
            store.LoadQuotes(File.ReadAllText(QuotePath));
            loaded = true;
            status = $"Loaded {store.QuestionCount} questions and {store.QuoteCount} quotes.";
        }
        catch (System.Exception ex)
        {
            loaded = false;
            status = "Could not load content: " + ex.Message;
        }
    }

    private void Save()
    {
        File.WriteAllText(QuestionPath, store.QuestionsToJson() + "\n");
        File.WriteAllText(QuotePath, store.QuotesToJson() + "\n");
        AssetDatabase.ImportAsset(QuestionPath);
        status = "Saved. Quote changes need a backend redeploy to reach players.";
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(status, MessageType.None);
        if (!loaded) { if (GUILayout.Button("Reload")) Load(); return; }

        int newTab = GUILayout.Toolbar(tab, new[] { "Questions", "Quotes", "Overview" });
        if (newTab != tab) { tab = newTab; ClearForm(); } // never edit a question ID as a quote
        scroll = EditorGUILayout.BeginScrollView(scroll);
        if (tab == 0) QuestionsTab();
        else if (tab == 1) QuotesTab();
        else OverviewTab();
        EditorGUILayout.EndScrollView();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Reload from files")) Load();
        if (GUILayout.Button("Save to files")) Save();
        EditorGUILayout.EndHorizontal();
    }

    private void QuestionsTab()
    {
        EditorGUILayout.LabelField(editId == "" ? "Add question" : "Edit " + editId, EditorStyles.boldLabel);
        formText = EditorGUILayout.TextField("Text", formText);
        formTags = EditorGUILayout.TextField("Topic tags (comma)", formTags);
        formOpening = EditorGUILayout.Toggle("Opening question", formOpening);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(editId == "" ? "Add" : "Update"))
        {
            string[] tags = formTags.Split(',');
            bool ok = editId == ""
                ? store.AddQuestion(formText, tags, formOpening, out string msg)
                : store.EditQuestion(editId, formText, tags, formOpening, out msg);
            status = ok ? (editId == "" ? "Added " + msg + ". Save to keep it." : "Updated " + editId + ". Save to keep it.") : msg;
            if (ok) ClearForm();
        }
        if (editId != "" && GUILayout.Button("Cancel")) ClearForm();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();
        search = EditorGUILayout.TextField("Search", search);
        foreach (QuestionDefinition q in store.FindQuestions(search))
        {
            EditorGUILayout.BeginHorizontal();
            string label = $"{q.questionId}{(store.IsControlQuestion(q.questionId) ? " (fixed)" : "")}: {q.questionText}  [{string.Join(", ", q.topicTags)}]";
            EditorGUILayout.LabelField(label, EditorStyles.wordWrappedLabel);
            if (GUILayout.Button("Edit", GUILayout.Width(50)))
            {
                editId = q.questionId; formText = q.questionText; formTags = string.Join(", ", q.topicTags); formOpening = q.isOpeningQuestion;
            }
            if (GUILayout.Button("Delete", GUILayout.Width(60)) &&
                EditorUtility.DisplayDialog("Delete question", "Delete " + q.questionId + "?", "Delete", "Cancel"))
            {
                status = store.DeleteQuestion(q.questionId, out string err) ? "Deleted " + q.questionId + ". Save to keep it." : err;
                GUIUtility.ExitGUI();
            }
            EditorGUILayout.EndHorizontal();
        }
    }

    private void QuotesTab()
    {
        EditorGUILayout.LabelField(editId == "" ? "Add quote" : "Edit " + editId, EditorStyles.boldLabel);
        if (editId == "") formQuoteId = EditorGUILayout.TextField("Quote ID", formQuoteId);
        formText = EditorGUILayout.TextField("Text", formText);
        formAttribution = EditorGUILayout.TextField("From", formAttribution);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(editId == "" ? "Add" : "Update"))
        {
            bool ok = editId == ""
                ? store.AddQuote(formQuoteId, formText, formAttribution, out string err)
                : store.EditQuote(editId, formText, formAttribution, out err);
            status = ok ? "Quote saved in the window. Save to keep it." : err;
            if (ok) ClearForm();
        }
        if (editId != "" && GUILayout.Button("Cancel")) ClearForm();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();
        foreach (QuoteDefinition q in new List<QuoteDefinition>(store.Quotes))
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"{q.quoteId}: \"{q.quoteText}\" — {q.quotefrom}", EditorStyles.wordWrappedLabel);
            if (GUILayout.Button("Edit", GUILayout.Width(50)))
            {
                editId = q.quoteId; formText = q.quoteText; formAttribution = q.quotefrom;
            }
            if (GUILayout.Button("Delete", GUILayout.Width(60)) &&
                EditorUtility.DisplayDialog("Delete quote", "Delete " + q.quoteId + "?", "Delete", "Cancel"))
            {
                status = store.DeleteQuote(q.quoteId, out string err) ? "Deleted " + q.quoteId + ". Save to keep it." : err;
                GUIUtility.ExitGUI();
            }
            EditorGUILayout.EndHorizontal();
        }
    }

    private void OverviewTab()
    {
        EditorGUILayout.LabelField($"{store.QuestionCount} questions, {store.QuoteCount} quotes", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Fixed first questions: " + string.Join(", ", store.Bank.controlQuestionIds));
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Questions per topic", EditorStyles.boldLabel);
        foreach (KeyValuePair<string, int> entry in store.QuestionsPerTopic())
            EditorGUILayout.LabelField(entry.Key, entry.Value.ToString());
    }

    private void ClearForm()
    {
        editId = ""; formText = ""; formTags = ""; formOpening = false; formQuoteId = "";
    }

}
