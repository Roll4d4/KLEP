using System;
using System.Collections.Generic;
using System.Globalization;
using Roll4d4.Klep.Core;
using Roll4d4.Klep.Unity.Diagnostics;

internal static class Program
{
    private static int assertions;

    private static void Main()
    {
        VerifyBoundedImmutableHistory();
        VerifyDeterministicFilteringAndFormatting();
        Console.WriteLine(
            $"KLEP Observatory smoke passed: {assertions} assertions.");
    }

    private static void VerifyBoundedImmutableHistory()
    {
        var history = new KLEPObservatoryBoundedHistory<string>();
        history.Append("a", 3);
        history.Append("b", 3);
        history.Append("c", 3);
        history.Append("d", 3);
        IReadOnlyList<string> first = history.GetSnapshot();
        Expect(first.Count == 3 && first[0] == "b" && first[2] == "d",
            "Bounded history evicts the oldest publication deterministically");
        history.Append("e", 2);
        IReadOnlyList<string> second = history.GetSnapshot();
        Expect(second.Count == 2 && second[0] == "d" && second[1] == "e",
            "A reduced capacity trims all excess oldest entries");
        Expect(first.Count == 3 && first[0] == "b" && first[2] == "d",
            "Later appends cannot rewrite an older history snapshot");
        ExpectThrows<NotSupportedException>(() =>
            ((IList<string>)second).Clear(),
            "Returned history snapshots are read-only");
        ExpectThrows<ArgumentNullException>(() => history.Append(null, 2),
            "Null diagnostic publications are rejected");
        ExpectThrows<ArgumentOutOfRangeException>(() => history.Append("x", 0),
            "Zero diagnostic capacity is rejected");
        ExpectThrows<ArgumentOutOfRangeException>(() => history.Append("x", 1025),
            "Diagnostic capacity is explicitly bounded");
    }

    private static void VerifyDeterministicFilteringAndFormatting()
    {
        Expect(KLEPObservatoryText.Matches("ammo", "NeedAmmo", "other"),
            "Filtering is case-insensitive over stored text");
        Expect(!KLEPObservatoryText.Matches("ammo", "health", null),
            "Filtering does not manufacture a match");
        Expect(KLEPObservatoryText.Matches(" ", (string[])null),
            "An empty filter includes all stored evidence");

        CultureInfo prior = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
            Expect(KLEPObservatoryText.FormatFloat(1.25d) == "1.25",
                "Numeric evidence formatting is invariant across host cultures");
        }
        finally
        {
            CultureInfo.CurrentCulture = prior;
        }

        var payload = new KLEPKeyPayload(new[]
        {
            new KeyValuePair<string, KLEPKeyValue>(
                "zeta", KLEPKeyValue.FromBoolean(true)),
            new KeyValuePair<string, KLEPKeyValue>(
                "alpha", KLEPKeyValue.FromInteger(2))
        });
        string formatted = KLEPObservatoryText.FormatPayload(payload);
        Expect(formatted == "{alpha=2:Integer, zeta=True:Boolean}",
            "Payload evidence uses canonical field order and explicit value kinds");
        Expect(KLEPObservatoryText.FormatPayload(payload) == formatted,
            "Identical immutable payloads format identically");
        Expect(KLEPObservatoryText.FormatPayload(KLEPKeyPayload.Empty) == "{}",
            "An empty payload is explicit rather than omitted");
    }

    private static void Expect(bool condition, string message)
    {
        assertions++;
        if (!condition)
        {
            throw new InvalidOperationException("Assertion failed: " + message);
        }
    }

    private static void ExpectThrows<TException>(Action action, string message)
        where TException : Exception
    {
        assertions++;
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }

        throw new InvalidOperationException("Assertion failed: " + message);
    }
}
