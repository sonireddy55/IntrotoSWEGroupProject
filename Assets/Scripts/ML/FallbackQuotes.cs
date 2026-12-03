using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class FallbackQuote
{
    public string quoteId;
    public string quoteText;
    public string quotefrom;
}

//Picks a safe quote from the answers' overall valence when the feedback backend can't be reached.
//Resources/ReflectionML/quotes.json is a copy of backend/quotes.json; FallbackQuotesTests keeps the two the same.
public static class FallbackQuotes
{
    public const string ResourcePath = "ReflectionML/quotes";

    //Used when the model can't run, so the player gets the safe quote instead of a guess
    public const string UnknownValence = "unknown";
    public const string UnknownQuoteId = "time";

    //Shown in place of the AI response. The History page hides cycles whose response is empty.
    public const string StatusLine = "Feedback is unavailable right now. Instead, reflect on this quote.";

    //Anything not listed here (including "unknown") gets UnknownQuoteId
    private static readonly Dictionary<string, string> QuoteIdByValence = new Dictionary<string, string>
    {
        { MLAlgorithm.Positive, "connection" },
        { MLAlgorithm.Neutral, "balance" },
        { MLAlgorithm.Negative, "comparison" },
    };

    [Serializable]
    private class QuoteList
    {
        public List<FallbackQuote> quotes = new List<FallbackQuote>();
    }

    public static string QuoteIdFor(string valence)
    {
        return valence != null && QuoteIdByValence.TryGetValue(valence, out string quoteId) ? quoteId : UnknownQuoteId;
    }

    public static FallbackQuote Pick(string valence, IList<FallbackQuote> quotes)
    {
        string quoteId = QuoteIdFor(valence);
        foreach (FallbackQuote quote in quotes)
        {
            if (quote.quoteId == quoteId)
            {
                return quote;
            }
        }
        throw new InvalidOperationException($"Fallback quote '{quoteId}' is missing from {ResourcePath}.json.");
    }

    //JsonUtility can't read a top-level array, so the file's array is wrapped in an object first
    public static List<FallbackQuote> Parse(string json)
    {
        return JsonUtility.FromJson<QuoteList>("{\"quotes\":" + json + "}").quotes;
    }

    public static List<FallbackQuote> Load()
    {
        TextAsset file = Resources.Load<TextAsset>(ResourcePath);
        if (file == null)
        {
            throw new InvalidOperationException($"Fallback quotes are missing from Assets/Resources/{ResourcePath}.json.");
        }
        return Parse(file.text);
    }
}
