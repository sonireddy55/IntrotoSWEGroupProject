
using System;
using System.Collections.Generic;

[Serializable]
public class AdminContentData
{
    public string id;
    public string text;
    public string details;
    public bool isOpeningQuestion;
}

[Serializable]
public class AdminQuestionData
{
    public string questionId;
    public string questionText;
    public List<string> topicTags;
    public bool isOpeningQuestion;
}

[Serializable]
public class AdminQuoteData
{
    public string quoteId;
    public string quoteText;
    public string quotefrom;
}

[Serializable]
public class AdminQuestionBank
{
    public List<string> controlQuestionIds;
    public List<AdminQuestionData> questions;
}

[Serializable]
public class AdminQuoteBank
{
    public List<AdminQuoteData> quotes;
}

