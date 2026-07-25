using System;
using System.IO;
using NoteFeatureSupport;

internal static class Program
{
    private static int Main(string[] args)
    {
        try
        {
            TestAcceptedTails();
            TestContainsSemantics();
            TestSourcePolicy();
            TestObjectPoolCapacityCommands();
            if (args.Length == 1)
                TestObjectPoolCapacityChart(args[0]);
            Console.WriteLine("NoteFeatureSupport.CoreTests: PASS");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("NoteFeatureSupport.CoreTests: FAIL");
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }

    private static void TestAcceptedTails()
    {
        var cases = new[]
        {
            new TailCase("!m", string.Empty),
            new TailCase("!m#12", "#12"),
            new TailCase("!m#F600", "#F600"),
            new TailCase("!m#12F600", "#12F600"),
            new TailCase("#12F600!m", "#12F600"),
            new TailCase("#12!mF600", "#12F600"),
            new TailCase("#F!m", "#F"),
            new TailCase("#1!m!y", "#1!y"),
            new TailCase("!y!m#1", "!y#1"),
            new TailCase("!m!m", string.Empty),
            new TailCase("abc!m", "abc"),
            new TailCase("!m##12", "##12"),
            new TailCase("!m#12F0", "#12F0")
        };

        for (var i = 0; i < cases.Length; i++)
        {
            MineTailParseResult result;
            string reason;
            Require(MineTailParser.TryParse(cases[i].Tail, out result, out reason), cases[i].Tail + ": " + reason);
            Require(result.IsMine, cases[i].Tail + " did not set IsMine");
            Require(result.SanitizedTail == cases[i].SanitizedTail, cases[i].Tail + " normalized incorrectly");
        }

        MineTailParseResult ordinary;
        string ordinaryReason;
        Require(MineTailParser.TryParse("#12F600", out ordinary, out ordinaryReason), ordinaryReason);
        Require(!ordinary.IsMine, "ordinary soflan tail was treated as Mine");
    }

    private static void TestContainsSemantics()
    {
        MineTailParseResult uppercase;
        string uppercaseReason;
        Require(MineTailParser.TryParse("!M", out uppercase, out uppercaseReason), uppercaseReason);
        Require(!uppercase.IsMine, "uppercase !M was treated as Mine");

        MineTailParseResult nullTail;
        string nullReason;
        Require(!MineTailParser.TryParse(null, out nullTail, out nullReason), "null tail was accepted");
        Require(!string.IsNullOrEmpty(nullReason), "null tail did not report a reason");

        Require(MineTailParser.CountMineMarkers("!m!M!m") == 2,
            "Mine marker count was not exact-case");
    }

    private static void TestSourcePolicy()
    {
        var convertingSources = new[]
        {
            MineResultSource.Live,
            MineResultSource.ForcedTimeout,
            MineResultSource.NaturalFinish
        };
        for (var i = 0; i < convertingSources.Length; i++)
        {
            Require(MinePolicyCore.ShouldConvert(true, convertingSources[i], true), convertingSources[i] + " did not convert");
            Require(!MinePolicyCore.ShouldConvert(true, convertingSources[i], false), convertingSources[i] + " ignored target mismatch");
        }

        Require(!MinePolicyCore.ShouldConvert(true, MineResultSource.Ghost, true), "Ghost result was converted");
        Require(!MinePolicyCore.ShouldConvert(true, MineResultSource.Generated, true), "Generated result was converted");
        Require(!MinePolicyCore.ShouldConvert(false, MineResultSource.Live, true), "ordinary result was converted");

        const int original = 5;
        const int tooLate = 14;
        const int critical = 7;
        Require(MinePolicyCore.ResolveTiming(
                    MineResultSource.Live,
                    MineCompletionSource.Automatic,
                    false,
                    original,
                    tooLate,
                    critical) == critical,
            "automatic live completion did not map to Critical");
        Require(MinePolicyCore.ResolveTiming(
                    MineResultSource.Live,
                    MineCompletionSource.Player,
                    false,
                    original,
                    tooLate,
                    critical) == tooLate,
            "player live completion did not map to Miss");
        Require(MinePolicyCore.ResolveTiming(
                    MineResultSource.Live,
                    MineCompletionSource.None,
                    false,
                    original,
                    tooLate,
                    critical) == tooLate,
            "unresolved live completion did not fail closed to Miss");
        Require(MinePolicyCore.ResolveTiming(
                    MineResultSource.Live,
                    MineCompletionSource.Automatic,
                    true,
                    original,
                    tooLate,
                    critical) == tooLate,
            "sticky Hold player input did not override automatic completion");
        Require(MinePolicyCore.ResolveTiming(
                    MineResultSource.ForcedTimeout,
                    MineCompletionSource.Automatic,
                    false,
                    original,
                    tooLate,
                    critical) == tooLate,
            "forced timeout did not map to Miss");
        Require(MinePolicyCore.ResolveTiming(
                    MineResultSource.NaturalFinish,
                    MineCompletionSource.Automatic,
                    false,
                    original,
                    tooLate,
                    critical) == tooLate,
            "natural finish did not map to Miss");
        Require(MinePolicyCore.ResolveTiming(
                    MineResultSource.Ghost,
                    MineCompletionSource.Player,
                    true,
                    original,
                    tooLate,
                    critical) == original,
            "Ghost timing was changed");
        Require(MinePolicyCore.ResolveTiming(
                    MineResultSource.Generated,
                    MineCompletionSource.Player,
                    true,
                    original,
                    tooLate,
                    critical) == original,
            "generated timing was changed");

        Require(!MinePolicyCore.ShouldEmitLiveMiss(
                MineResultSource.Live,
                MineCompletionSource.Automatic,
                false,
                tooLate,
                tooLate),
            "automatic Mine completion emitted MISS audio");
        Require(MinePolicyCore.ShouldEmitLiveMiss(
                MineResultSource.Live,
                MineCompletionSource.Player,
                false,
                tooLate,
                tooLate),
            "player-owned Mine MISS did not emit feedback");
        Require(MinePolicyCore.ShouldEmitLiveMiss(
                MineResultSource.Live,
                MineCompletionSource.Automatic,
                true,
                tooLate,
                tooLate),
            "player-triggered Hold MISS did not emit feedback");
        Require(!MinePolicyCore.ShouldEmitLiveMiss(
                MineResultSource.ForcedTimeout,
                MineCompletionSource.Player,
                true,
                tooLate,
                tooLate),
            "forced timeout emitted live MISS audio");
        Require(!MinePolicyCore.ShouldEmitLiveMiss(
                MineResultSource.Live,
                MineCompletionSource.Player,
                true,
                critical,
                tooLate),
            "Critical Mine result emitted MISS audio");
    }

    private static void TestObjectPoolCapacityCommands()
    {
        var valid = ObjectPoolCapacityCommandParser.Parse(
            "VERSION\t0.00.00\t1.04.00\r\n" +
            "BreakArrowObjectPoolCapacity\t640\r\n" +
            "ArrowObjectPoolCapacity\t2048\r\n" +
            "breakArrowObjectPoolCapacity\t9999\r\n");
        Require(valid.Commands.Count == 2, "valid MA2 capacity command count mismatch");
        Require(valid.Issues.Count == 0, "valid MA2 capacity commands reported issues");
        int capacity;
        Require(valid.Commands.TryGetValue(ObjectPoolCapacityKeys.BreakArrow, out capacity) && capacity == 640,
            "BreakArrowObjectPoolCapacity was not parsed");
        Require(valid.Commands.TryGetValue(ObjectPoolCapacityKeys.Arrow, out capacity) && capacity == 2048,
            "ArrowObjectPoolCapacity was not parsed");

        var malformed = ObjectPoolCapacityCommandParser.Parse(
            "TapObjectPoolCapacity 128\n" +
            "HoldObjectPoolCapacity\tinvalid\n" +
            "StarObjectPoolCapacity\t128\textra\n" +
            "GuideObjectPoolCapacity\n");
        Require(malformed.Commands.Count == 0, "malformed MA2 capacity command was accepted");
        Require(malformed.Issues.Count == 4, "malformed MA2 capacity issue count mismatch");
        for (var i = 0; i < malformed.Issues.Count; i++)
            Require(malformed.Issues[i].IsError, "malformed MA2 capacity command was not an error");

        var clamped = ObjectPoolCapacityCommandParser.Parse(
            "\uFEFFSlideObjectPoolCapacity\t1\n" +
            "ArrowObjectPoolCapacity\t1024\n" +
            "ArrowObjectPoolCapacity\t2048\n");
        Require(clamped.Commands.TryGetValue(ObjectPoolCapacityKeys.Slide, out capacity) && capacity == 24,
            "SlideObjectPoolCapacity was not clamped to the original capacity");
        Require(clamped.Commands.TryGetValue(ObjectPoolCapacityKeys.Arrow, out capacity) && capacity == 2048,
            "duplicate MA2 capacity command did not use the last valid value");
        Require(clamped.Issues.Count == 2, "clamp/duplicate MA2 capacity warnings mismatch");
        Require(!clamped.Issues[0].IsError && !clamped.Issues[1].IsError,
            "clamp/duplicate MA2 capacity issue was treated as fatal");
    }

    private static void TestObjectPoolCapacityChart(string path)
    {
        var parsed = ObjectPoolCapacityCommandParser.Parse(File.ReadAllText(path));
        int capacity;
        Require(parsed.Commands.TryGetValue(ObjectPoolCapacityKeys.Arrow, out capacity) && capacity == 2048,
            "problem chart did not contain ArrowObjectPoolCapacity=2048");
        Require(parsed.Issues.Count == 0, "problem chart capacity command reported an issue");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private readonly struct TailCase
    {
        internal TailCase(string tail, string sanitizedTail)
        {
            Tail = tail;
            SanitizedTail = sanitizedTail;
        }

        internal string Tail { get; }
        internal string SanitizedTail { get; }
    }
}
