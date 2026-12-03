
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

public class AdminContentRow : MonoBehaviour
{
    public TMP_Text idText;
    public TMP_Text contentText;

    public Button editButton;
    public Button deleteButton;

    public void Setup(
        AdminContentData item,
        Action<AdminContentData> editAction,
        Action<AdminContentData> deleteAction)
    {
        idText.text = item.id;
        contentText.text = item.text;

        editButton.onClick.RemoveAllListeners();
        deleteButton.onClick.RemoveAllListeners();

        editButton.onClick.AddListener(
            () => editAction(item));

        deleteButton.onClick.AddListener(
            () => deleteAction(item));
    }
}

