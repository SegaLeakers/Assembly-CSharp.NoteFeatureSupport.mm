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
            TestRejectedTails();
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
            new TailCase("!m", string.Empty, true, false, false),
            new TailCase("!m#12", "#12", true, false, false),
            new TailCase("#12!mF600", "#12F600", true, false, false),
            new TailCase("abc!m", "abc", true, false, false),
            new TailCase("!y", string.Empty, false, true, false),
            new TailCase("!y#F600", "#F600", false, true, false),
            new TailCase("#12!y", "#12", false, true, false),
            new TailCase("!yh", string.Empty, false, false, true),
            new TailCase("#12!yh", "#12", false, false, true),
            new TailCase("!yh!y", string.Empty, false, true, true),
            new TailCase("#12!y!yhF600", "#12F600", false, true, true),
            new TailCase("#12F600", "#12F600", false, false, false)
        };

        for (var i = 0; i < cases.Length; i++)
        {
            NoteModifierTailParseResult result;
            string reason;
            Require(NoteModifierTailParser.TryParse(cases[i].Tail, out result, out reason), cases[i].Tail + ": " + reason);
            Require(result.IsMine == cases[i].IsMine, cases[i].Tail + " Mine state mismatch");
            Require(result.IsForceYellow == cases[i].IsForceYellow, cases[i].Tail + " !y state mismatch");
            Require(result.IsForceYellowMovingStar == cases[i].IsForceYellowMovingStar,
                cases[i].Tail + " !yh state mismatch");
            Require(result.SanitizedTail == cases[i].SanitizedTail, cases[i].Tail + " normalized incorrectly");
        }

        MineTailParseResult ordinary;
        string ordinaryReason;
        Require(MineTailParser.TryParse("#12F600", out ordinary, out ordinaryReason), ordinaryReason);
        Require(!ordinary.IsMine, "ordinary soflan tail was treated as Mine");
    }

    private static void TestRejectedTails()
    {
        var rejected = new[]
        {
            "!m!m",
            "!y!y",
            "!yh!yh",
            "!m!y",
            "!yh!m",
            "!M",
            "!Y",
            "!z",
            "!"
        };
        for (var i = 0; i < rejected.Length; i++)
        {
            NoteModifierTailParseResult rejectedResult;
            string rejectedReason;
            Require(!NoteModifierTailParser.TryParse(rejected[i], out rejectedResult, out rejectedReason),
                rejected[i] + " was accepted");
            Require(!string.IsNullOrEmpty(rejectedReason), rejected[i] + " did not report a reason");
        }

        NoteModifierTailParseResult nullTail;
        string nullReason;
        Require(!NoteModifierTailParser.TryParse(null, out nullTail, out nullReason), "null tail was accepted");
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
        string chartText;
        using (var reader = LCPackage.Manager.OpenText(path))
            chartText = reader.ReadToEnd();
        var parsed = ObjectPoolCapacityCommandParser.Parse(chartText);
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
        internal TailCase(
            string tail,
            string sanitizedTail,
            bool isMine,
            bool isForceYellow,
            bool isForceYellowMovingStar)
        {
            Tail = tail;
            SanitizedTail = sanitizedTail;
            IsMine = isMine;
            IsForceYellow = isForceYellow;
            IsForceYellowMovingStar = isForceYellowMovingStar;
        }

        internal string Tail { get; }
        internal string SanitizedTail { get; }
        internal bool IsMine { get; }
        internal bool IsForceYellow { get; }
        internal bool IsForceYellowMovingStar { get; }
    }
}
