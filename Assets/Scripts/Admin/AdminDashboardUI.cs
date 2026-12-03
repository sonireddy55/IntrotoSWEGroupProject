
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class AdminDashboardUI : MonoBehaviour
{
    [Header("Dashboard")]
    public Button questionsButton;
    public Button quotesButton;
    public Button addContentButton;
    public Button refreshButton;

    public TMP_Text contentTitle;
    public TMP_Text addButtonText;
    public TMP_Text statusText;

    [Header("Content List")]
    public Transform contentContainer;
    public AdminContentRow rowPrefab;
    public ScrollRect contentScrollRect;

    [Header("Content Editor")]
    public GameObject contentEditorOverlay;
    public TMP_Text editorTitle;
    public TMP_Text idLabel;
    public TMP_Text contentLabel;
    public TMP_Text detailsLabel;

    public TMP_InputField idInput;
    public TMP_InputField contentInput;
    public TMP_InputField detailsInput;

    public Toggle openingQuestionToggle;
    public Button saveButton;
    public Button cancelButton;

    [Header("Delete Confirmation")]
    public GameObject deleteConfirmationOverlay;
    public TMP_Text confirmationText;
    public Button confirmDeleteButton;
    public Button cancelDeleteButton;

    private List<AdminContentData> questions =
        new List<AdminContentData>();

    private List<AdminContentData> quotes =
        new List<AdminContentData>();

    private bool showingQuestions = true;

    private AdminContentData editingItem;
    private AdminContentData deletingItem;

    private List<AdminContentData> CurrentList
    {
        get
        {
            return showingQuestions ? questions : quotes;
        }
    }

    private void Start()
    {
        questionsButton.onClick.AddListener(ShowQuestions);
        quotesButton.onClick.AddListener(ShowQuotes);
        addContentButton.onClick.AddListener(OpenAddEditor);
        refreshButton.onClick.AddListener(RefreshContent);

        saveButton.onClick.AddListener(SaveContent);
        cancelButton.onClick.AddListener(CloseEditor);

        confirmDeleteButton.onClick.AddListener(DeleteContent);
        cancelDeleteButton.onClick.AddListener(CloseDeletePopup);

        contentEditorOverlay.SetActive(false);
        deleteConfirmationOverlay.SetActive(false);

        LoadTestData();
        ShowQuestions();
    }

    private void LoadTestData()
    {
        questions.Add(new AdminContentData
        {
            id = "q001",
            text = "How does social media affect your mood?",
            details = "social media, emotions",
            isOpeningQuestion = false
        });

        questions.Add(new AdminContentData
        {
            id = "q002",
            text = "What is one healthy digital habit?",
            details = "habits, wellness",
            isOpeningQuestion = false
        });

        questions.Add(new AdminContentData
        {
            id = "q003",
            text = "How often do you take breaks from technology?",
            details = "screen time, balance",
            isOpeningQuestion = false
        });

        questions.Add(new AdminContentData
        {
            id = "q004",
            text = "What activities help you relax?",
            details = "relaxation, wellness",
            isOpeningQuestion = false
        });

        quotes.Add(new AdminContentData
        {
            id = "quote001",
            text = "Small steps lead to meaningful change.",
            details = "Sample quote"
        });

        quotes.Add(new AdminContentData
        {
            id = "quote002",
            text = "Make time for what matters most.",
            details = "Sample quote"
        });
    }

    public void ShowQuestions()
    {
        showingQuestions = true;

        contentTitle.text = "Manage Questions";
        addButtonText.text = "+ Add Question";

        RefreshContent();
    }

    public void ShowQuotes()
    {
        showingQuestions = false;

        contentTitle.text = "Manage Quotes";
        addButtonText.text = "+ Add Quote";

        RefreshContent();
    }

    public void RefreshContent()
    {
        foreach (Transform child in contentContainer)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        foreach (AdminContentData item in CurrentList)
        {
            AdminContentRow row =
                Instantiate(rowPrefab, contentContainer);

            row.Setup(item, OpenEditEditor, OpenDeletePopup);
        }

        string contentType =
            showingQuestions ? "questions" : "quotes";

        statusText.text =
            "Showing " + CurrentList.Count + " " + contentType;

        Canvas.ForceUpdateCanvases();

        if (contentScrollRect != null)
        {
            contentScrollRect.StopMovement();
            contentScrollRect.verticalNormalizedPosition = 1f;
        }
    }

    private void ConfigureEditorLabels()
    {
        idLabel.text =
            showingQuestions ? "Question ID" : "Quote ID";

        contentLabel.text =
            showingQuestions ? "Question Text" : "Quote Text";

        detailsLabel.text =
            showingQuestions ? "Topic Tags" : "Attribution";

        openingQuestionToggle.gameObject.SetActive(
            showingQuestions);
    }

    public void OpenAddEditor()
    {
        editingItem = null;

        ConfigureEditorLabels();

        editorTitle.text =
            showingQuestions ? "Add Question" : "Add Quote";

        idInput.interactable = true;

        idInput.text = "";
        contentInput.text = "";
        detailsInput.text = "";
        openingQuestionToggle.isOn = false;

        contentEditorOverlay.SetActive(true);
    }

    public void OpenEditEditor(AdminContentData item)
    {
        editingItem = item;

        ConfigureEditorLabels();

        editorTitle.text =
            showingQuestions ? "Edit Question" : "Edit Quote";

        idInput.text = item.id;
        contentInput.text = item.text;
        detailsInput.text = item.details;

        openingQuestionToggle.isOn =
            item.isOpeningQuestion;

        idInput.interactable = false;

        contentEditorOverlay.SetActive(true);
    }

    public void SaveContent()
    {
        string id = idInput.text.Trim();
        string text = contentInput.text.Trim();
        string details = detailsInput.text.Trim();

        if (string.IsNullOrWhiteSpace(id) ||
            string.IsNullOrWhiteSpace(text))
        {
            editorTitle.text = "ID and text are required";
            return;
        }

        if (editingItem == null)
        {
            bool duplicate = CurrentList.Exists(
                item => item.id == id);

            if (duplicate)
            {
                editorTitle.text = "ID already exists";
                return;
            }

            CurrentList.Add(new AdminContentData
            {
                id = id,
                text = text,
                details = details,
                isOpeningQuestion =
                    showingQuestions &&
                    openingQuestionToggle.isOn
            });
        }
        else
        {
            editingItem.text = text;
            editingItem.details = details;

            editingItem.isOpeningQuestion =
                showingQuestions &&
                openingQuestionToggle.isOn;
        }

        CloseEditor();
        RefreshContent();

        statusText.text = "Content saved successfully (test)";
    }

    public void CloseEditor()
    {
        contentEditorOverlay.SetActive(false);
        editingItem = null;
    }

    public void OpenDeletePopup(AdminContentData item)
    {
        deletingItem = item;

        confirmationText.text =
            "Are you sure you want to delete this content?\n\n"
            + item.id + "\n\n"
            + item.text;

        deleteConfirmationOverlay.SetActive(true);
    }

    public void DeleteContent()
    {
        if (deletingItem == null)
        {
            return;
        }

        CurrentList.Remove(deletingItem);

        CloseDeletePopup();
        RefreshContent();

        statusText.text = "Content deleted successfully (test)";
    }

    public void CloseDeletePopup()
    {
        deleteConfirmationOverlay.SetActive(false);
        deletingItem = null;
    }
}

