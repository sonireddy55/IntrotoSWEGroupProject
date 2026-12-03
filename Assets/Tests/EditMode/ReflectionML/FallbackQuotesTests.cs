using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

//Checks the fallback quotes: the Unity copy matches the backend's quotes.json, and every valence gets the agreed quote.
//Run in Unity: Window > General > Test Runner > EditMode.
public class FallbackQuotesTests
{
    private static List<FallbackQuote> BackendQuotes()
    {
        string path = Path.Combine(Application.dataPath, "..", "backend", "quotes.json");
        Assert.IsTrue(File.Exists(path), "backend/quotes.json not found at " + path);
        return FallbackQuotes.Parse(File.ReadAllText(path));
    }

    [Test]
    public void UnityCopy_MatchesBackendQuotes()
    {
        List<FallbackQuote> backend = BackendQuotes();
        List<FallbackQuote> unity = FallbackQuotes.Load();

        Assert.AreEqual(backend.Count, unity.Count,
            "Quote count differs. Copy backend/quotes.json to Assets/Resources/ReflectionML/quotes.json.");
        for (int i = 0; i < backend.Count; i++)
        {
            Assert.AreEqual(backend[i].quoteId, unity[i].quoteId, $"quoteId differs at index {i}");
            Assert.AreEqual(backend[i].quoteText, unity[i].quoteText, $"quoteText differs for '{backend[i].quoteId}'");
            Assert.AreEqual(backend[i].quotefrom, unity[i].quotefrom, $"quotefrom differs for '{backend[i].quoteId}'");
        }
    }

    [TestCase(MLAlgorithm.Positive, "connection")]
    [TestCase(MLAlgorithm.Neutral, "balance")]
    [TestCase(MLAlgorithm.Negative, "comparison")]
    [TestCase(FallbackQuotes.UnknownValence, "time")]
    public void EachValence_GetsTheAgreedQuote(string valence, string expectedQuoteId)
    {
        FallbackQuote quote = FallbackQuotes.Pick(valence, FallbackQuotes.Load());

        Assert.AreEqual(expectedQuoteId, quote.quoteId);
        Assert.IsFalse(string.IsNullOrWhiteSpace(quote.quoteText));
        Assert.IsFalse(string.IsNullOrWhiteSpace(quote.quotefrom));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("not-a-valence")]
    public void UnexpectedValence_GetsTheSafeQuote(string valence)
    {
        Assert.AreEqual(FallbackQuotes.UnknownQuoteId, FallbackQuotes.Pick(valence, FallbackQuotes.Load()).quoteId);
    }

    [Test]
    public void StatusLine_IsNotEmpty()
    {
        //The History page skips cycles with an empty AI response, so the fallback must always fill it
        Assert.IsFalse(string.IsNullOrWhiteSpace(FallbackQuotes.StatusLine));
    }
}
