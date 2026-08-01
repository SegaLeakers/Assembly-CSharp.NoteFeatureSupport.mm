using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Manager;
using NoteFeatureSupport;

internal static class Program
{
    private static int Main(string[] args)
    {
        try
        {
            TestValidRecords();
            TestInvalidLocations();
            TestStrictPrivateTails();
            TestConnectedSlideOwnership();
            TestYellowSlideSemantics();
            TestShlCommandContract();
            TestSlideTopologySimulator();
            if (args.Length == 1)
                TestChartFile(args[0]);
            else if (args.Length == 3 && args[0] == "--compare-slide-topology")
                CompareSlideTopology(args[1], args[2]);
            else if (args.Length != 0)
                throw new ArgumentException(
                    "Usage: [chart.ma2] or --compare-slide-topology <old.ma2> <new.ma2>");
            System.Console.WriteLine("NoteFeatureSupport.ChartTests: PASS");
            return 0;
        }
        catch (Exception exception)
        {
            System.Console.Error.WriteLine("NoteFeatureSupport.ChartTests: FAIL");
            System.Console.Error.WriteLine(exception);
            return 1;
        }
    }

    private static void TestSlideTopologySimulator()
    {
        const string header =
            "RESOLUTION\t384\n" +
            "BPM\t0\t0\t120\n";
        var unsafeReport = Ma2SlideTopologySimulator.AnalyzeContent(
            header +
            "NMSI_\t0\t0\t0\t0\t96\t2\n" +
            "NMSI_\t0\t96\t2\t0\t96\t4\n" +
            "T_REC_SLD\t2\n");
        Require(unsafeReport.RootCaptureCount == 1,
            "topology simulator did not detect an ordinary root capture");
        Require(!unsafeReport.IsTopologySafe,
            "topology simulator marked a captured root as safe");

        var safeReport = Ma2SlideTopologySimulator.AnalyzeContent(
            header +
            "NMSI_\t0\t0\t0\t0\t95\t2\n" +
            "NMSI_\t0\t96\t2\t0\t96\t4\n" +
            "T_REC_SLD\t2\n");
        Require(safeReport.RootCaptureCount == 0,
            "topology simulator reported a root capture after one-Grid separation");
        Require(safeReport.IsTopologySafe,
            "topology simulator rejected a separated Slide pair");
    }

    private static void CompareSlideTopology(string oldPath, string newPath)
    {
        var oldReport = Ma2SlideTopologySimulator.AnalyzeFile(oldPath);
        var newReport = Ma2SlideTopologySimulator.AnalyzeFile(newPath);
        System.Console.WriteLine("OLD_TOPOLOGY " + oldReport);
        System.Console.WriteLine("NEW_TOPOLOGY " + newReport);

        Require(oldReport.RootCaptureCount > 0,
            "comparison baseline did not reproduce an ordinary root capture");
        Require(oldReport.SlideBranchCount == newReport.SlideBranchCount,
            "adaptive conversion changed the number of Slide branches");
        Require(newReport.Resolution == 192000,
            "adaptive real-chart output did not use resolution 192000");
        Require(newReport.IsTopologySafe,
            "adaptive real-chart output still contains unsafe Slide topology: " + newReport);
        Require(newReport.DeclaredSlideBranchCount == newReport.SlideBranchCount,
            "adaptive real-chart Slide totals do not match emitted roots");
    }

    private static void TestChartFile(string path)
    {
        var lines = ReadAllLines(path);
        var records = new List<MA2Record>();
        var expectedMineCount = 0;
        for (var i = 0; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
                continue;

            var record = new MA2Record(lines[i]);
            if (!record.getType().isValid())
            {
                Require(MineTailParser.CountMineMarkers(lines[i]) == 0,
                    $"unknown record contains a Mine marker at {path}:{i + 1}");
                continue;
            }
            records.Add(record);
            if (record.getType().getCategory() == Ma2Category.MA2_Note
                && record._str.Exists(field => field != null && field.Contains("!m")))
                expectedMineCount++;
        }

        var recordList = new MA2RecordList(records);
        var map = NoteModifierChartLoader.CreateTailMap();
        bool hasMine;
        bool hasForceYellow;
        NoteModifierChartError error;
        Require(NoteModifierChartLoader.TryPrepare(
                path,
                recordList,
                map,
                out hasMine,
                out hasForceYellow,
                out error),
            error?.ToString());
        Require(hasMine, "generated chart did not contain Mine records");
        Require(!hasForceYellow, "generated Mine chart unexpectedly contained Force Yellow");
        var actualMineCount = map.Values.Count(info => info.IsMine);
        Require(actualMineCount == expectedMineCount,
            $"generated chart Mine count mismatch: expected {expectedMineCount}, actual {actualMineCount}");
        for (var i = 0; i < records.Count; i++)
        {
            var record = records[i];
            if (record.getType().getCategory() == Ma2Category.MA2_Note
                && record._str.Exists(field => field != null && field.Contains("!m")))
            {
                Require(map.ContainsKey(record),
                    $"Mine record was not mapped: type={record.getType().getEnumName()}, bar={record.getBar()}, grid={record.getGrid()}, pos={record.getPos()}");
            }
        }
    }

    private static string[] ReadAllLines(string path)
    {
        var lines = new List<string>();
        using (var reader = LCPackage.Manager.OpenText(path))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
                lines.Add(line);
        }
        return lines.ToArray();
    }

    private static void TestValidRecords()
    {
        var records = CreateRecords(
            "NMTAP\t0\t0\t0\t!m",
            "NMHLD\t0\t24\t1\t96\t!m#12",
            "NMTTP\t0\t48\t2\tB\t0\tM1\t#12F600!m",
            "NMTHO\t0\t72\t3\t96\tB\t0\tM1\t!m#F600",
            "NMSTR\t1\t0\t4\t!y",
            "NMSI_\t1\t0\t4\t96\t384\t6\t!yh#12F600",
            "CNSI_\t1\t480\t6\t0\t192\t0\t#1!y",
            "NMTAP\t1\t48\t6\t!y#1",
            "NMTAP\t2\t0\t0");

        var map = NoteModifierChartLoader.CreateTailMap();
        bool hasMine;
        bool hasForceYellow;
        NoteModifierChartError error;
        Require(NoteModifierChartLoader.TryPrepare(
                "valid.ma2",
                records,
                map,
                out hasMine,
                out hasForceYellow,
                out error),
            error?.ToString());
        Require(hasMine, "valid chart did not report Mine notes");
        Require(hasForceYellow, "valid chart did not report Force Yellow notes");
        Require(map.Count == records.Count, "note source ordinal map count mismatch");
        Require(map[records[2]].SanitizedTail == "#12F600", "Soflan tail was not preserved");
        Require(map[records[5]].RecordOrdinal == 6, "record ordinal mismatch");
        Require(map[records[4]].IsForceYellow, "star-head !y was not mapped");
        Require(map[records[5]].IsForceYellowMovingStar && map[records[5]].SanitizedTail == "#12F600",
            "slide-root !yh was not mapped");
        Require(map[records[6]].IsForceYellow && map[records[6]].SanitizedTail == "#1",
            "connected-segment !y was not mapped");
        Require(!map[records[8]].HasPrivateModifier && map[records[8]].RecordOrdinal == 9,
            "ordinary note source metadata was not retained");
    }

    private static void TestInvalidLocations()
    {
        AssertRejected("NMTAP\t0\t!m\t0", "single final tab-separated");
        AssertRejected("NMTAP\t0\t0\t0\t#12\t!m", "single final tab-separated");
        AssertRejected("BPM\t0\t0\t120\t!m", "only valid on MA2 note records");
    }

    private static void TestStrictPrivateTails()
    {
        var records = CreateRecords(
            "NMTAP\t0\t24\t1\t!m##12",
            "NMTAP\t0\t48\t2\t!m#12F0",
            "NMTAP\t0\t72\t3\tabc!m");
        var map = NoteModifierChartLoader.CreateTailMap();
        bool hasMine;
        bool hasForceYellow;
        NoteModifierChartError error;
        Require(NoteModifierChartLoader.TryPrepare(
                "opaque-tail.ma2",
                records,
                map,
                out hasMine,
                out hasForceYellow,
                out error),
            error?.ToString());
        Require(hasMine && !hasForceYellow, "opaque-tail chart modifier summary mismatch");
        Require(map[records[0]].SanitizedTail == "##12", "opaque ## tail was changed");
        Require(map[records[1]].SanitizedTail == "#12F0", "Soflan validation leaked into modifier parsing");
        Require(map[records[2]].SanitizedTail == "abc", "embedded !m was not removed");

        AssertRejected("NMTAP\t0\t0\t0\t!m!m", "duplicate !m");
        AssertRejected("NMTAP\t0\t0\t0\t!y!y", "duplicate !y");
        AssertRejected("NMSI_\t0\t0\t0\t96\t384\t2\t!yh!yh", "duplicate !yh");
        AssertRejected("NMTAP\t0\t0\t0\t!m!y", "cannot coexist");
        AssertRejected("NMTAP\t0\t0\t0\t!M", "unknown or malformed");
        AssertRejected("NMTAP\t0\t0\t0\t!z", "unknown or malformed");
    }

    private static void TestConnectedSlideOwnership()
    {
        var root = CreateNote(NotesTypeID.Def.Slide, true, 1, "!m");
        var child = CreateNote(NotesTypeID.Def.ConnectSlide, true, 2, "!m");
        var grandchild = CreateNote(NotesTypeID.Def.ConnectSlide, true, 3, "!m");
        root.child.Add(child);
        child.child.Add(grandchild);
        var noHeadChain = new NoteDataList { root, child, grandchild };
        MineChartError error;
        Require(MineChartLoader.TryNormalizeSlideChains("no-head.ma2", noHeadChain, out error),
            "valid multi-segment no-head connected Slide was rejected: " + error);

        var inconsistentRoot = CreateNote(NotesTypeID.Def.Slide, true, 4, "!m");
        var consistentChild = CreateNote(NotesTypeID.Def.ConnectSlide, true, 5, "!m");
        var inconsistentChild = CreateNote(NotesTypeID.Def.ConnectSlide, false, 6, string.Empty);
        inconsistentRoot.child.Add(consistentChild);
        consistentChild.child.Add(inconsistentChild);
        Require(!MineChartLoader.TryNormalizeSlideChains(
                "inconsistent.ma2",
                new NoteDataList { inconsistentRoot, consistentChild, inconsistentChild },
                out error),
            "deep inconsistent connected Slide was accepted");

        var orphan = CreateNote(NotesTypeID.Def.ConnectSlide, true, 7, "!m");
        Require(!MineChartLoader.TryNormalizeSlideChains("orphan.ma2", new NoteDataList { orphan }, out error),
            "orphan Mine ConnectSlide was accepted");
    }

    private static void TestYellowSlideSemantics()
    {
        var head = CreateYellowNote(NotesTypeID.Def.Star, false, true, false, 1, "!y");
        var root = CreateYellowNote(NotesTypeID.Def.Slide, false, false, true, 2, "!yh");
        var connect = CreateYellowNote(NotesTypeID.Def.ConnectSlide, false, true, false, 3, "!y");
        head.child.Add(root);
        root.parent = head;
        root.child.Add(connect);
        connect.parent = head;

        List<NoteModifierChartWarning> warnings;
        NoteModifierChartError error;
        Require(NoteModifierChartLoader.TryValidateAndNormalizeYellow(
                "valid-yellow.ma2",
                new NoteDataList { head, root, connect },
                out warnings,
                out error),
            "valid connected Yellow Slide was rejected: " + error);
        Require(warnings.Count == 0, "valid explicit !yh emitted a legacy warning");

        var sharedHead = CreateYellowNote(NotesTypeID.Def.Star, false, true, false, 10, "!y");
        var visibleBranch = CreateYellowNote(NotesTypeID.Def.Slide, false, false, true, 11, "!yh");
        var breakBranch = CreateYellowNote(NotesTypeID.Def.BreakSlide, false, false, false, 12, string.Empty);
        sharedHead.child.Add(visibleBranch);
        sharedHead.child.Add(breakBranch);
        visibleBranch.parent = sharedHead;
        breakBranch.parent = sharedHead;
        Require(NoteModifierChartLoader.TryValidateAndNormalizeYellow(
                "same-head.ma2",
                new NoteDataList { sharedHead, visibleBranch, breakBranch },
                out warnings,
                out error),
            "independent same-head Break branch was rejected: " + error);

        var legacyHead = CreateYellowNote(NotesTypeID.Def.Star, false, true, false, 20, "!y");
        var legacyRoot = CreateYellowNote(NotesTypeID.Def.Slide, false, false, false, 21, string.Empty);
        var legacySecondRoot = CreateYellowNote(NotesTypeID.Def.Slide, false, false, false, 22, string.Empty);
        legacyHead.child.Add(legacyRoot);
        legacyHead.child.Add(legacySecondRoot);
        legacyRoot.parent = legacyHead;
        legacySecondRoot.parent = legacyHead;
        Require(NoteModifierChartLoader.TryValidateAndNormalizeYellow(
                "legacy.ma2",
                new NoteDataList { legacyHead, legacyRoot, legacySecondRoot },
                out warnings,
                out error),
            "legacy visible Yellow branch was rejected: " + error);
        Require(warnings.Count == 1
                && legacyRoot.isForceYellowMovingStar
                && !legacySecondRoot.isForceYellowMovingStar,
            "legacy Yellow compatibility did not infer only the first visible branch");

        var ordinarySharedHead = CreateYellowNote(NotesTypeID.Def.Star, false, false, false, 23, string.Empty);
        var ordinaryVisibleRoot = CreateYellowNote(NotesTypeID.Def.Slide, false, false, false, 24, string.Empty);
        var yellowSecondRoot = CreateYellowNote(NotesTypeID.Def.Slide, false, false, true, 25, "!yh");
        ordinarySharedHead.child.Add(ordinaryVisibleRoot);
        ordinarySharedHead.child.Add(yellowSecondRoot);
        ordinaryVisibleRoot.parent = ordinarySharedHead;
        yellowSecondRoot.parent = ordinarySharedHead;
        Require(NoteModifierChartLoader.TryValidateAndNormalizeYellow(
                "same-head-yellow.ma2",
                new NoteDataList { ordinarySharedHead, ordinaryVisibleRoot, yellowSecondRoot },
                out warnings,
                out error),
            "branch-local Yellow on a secondary same-head branch was rejected: " + error);
        Require(warnings.Count == 0 && yellowSecondRoot.isForceYellowMovingStar,
            "secondary same-head branch did not retain its independent !yh state");

        var naturalHead = CreateYellowNote(NotesTypeID.Def.Star, false, true, false, 30, "!y");
        naturalHead.isEach = true;
        var naturalRoot = CreateYellowNote(NotesTypeID.Def.Slide, false, true, true, 31, "!yh!y");
        naturalHead.child.Add(naturalRoot);
        naturalRoot.parent = naturalHead;
        var naturalTap = CreateYellowNote(NotesTypeID.Def.Tap, false, true, false, 32, "!y");
        naturalTap.isEach = true;
        Require(NoteModifierChartLoader.TryValidateAndNormalizeYellow(
                "natural-each.ma2",
                new NoteDataList { naturalHead, naturalRoot, naturalTap },
                out warnings,
                out error),
            "natural EACH Yellow normalization was rejected: " + error);
        Require(!naturalHead.isForceYellow && !naturalRoot.isForceYellowMovingStar && !naturalTap.isForceYellow,
            "natural EACH did not clear head/moving-star Force Yellow state");
        Require(naturalRoot.isForceYellow, "natural EACH incorrectly cleared Slide path Yellow");

        var missingHeadFlag = CreateYellowNote(NotesTypeID.Def.Star, false, false, false, 40, string.Empty);
        var unexpectedMoving = CreateYellowNote(NotesTypeID.Def.Slide, false, false, true, 41, "!yh");
        missingHeadFlag.child.Add(unexpectedMoving);
        unexpectedMoving.parent = missingHeadFlag;
        Require(!NoteModifierChartLoader.TryValidateAndNormalizeYellow(
                "mismatch.ma2",
                new NoteDataList { missingHeadFlag, unexpectedMoving },
                out warnings,
                out error)
                && error.Reason.Contains("has no !y"),
            "first visible branch !yh without head !y was accepted");

        var invalidTapMoving = CreateYellowNote(NotesTypeID.Def.Tap, false, false, true, 42, "!yh");
        Require(!NoteModifierChartLoader.TryValidateAndNormalizeYellow(
                "tap-moving-star.ma2",
                new NoteDataList { invalidTapMoving },
                out warnings,
                out error)
                && error.Reason.Contains("root Slide body"),
            "Tap !yh was accepted");

        var ordinaryRoot = CreateYellowNote(NotesTypeID.Def.Slide, false, false, false, 43, string.Empty);
        var invalidConnectMoving = CreateYellowNote(NotesTypeID.Def.ConnectSlide, false, false, true, 44, "!yh");
        ordinaryRoot.child.Add(invalidConnectMoving);
        Require(!NoteModifierChartLoader.TryValidateAndNormalizeYellow(
                "connect-moving-star.ma2",
                new NoteDataList { ordinaryRoot, invalidConnectMoving },
                out warnings,
                out error)
                && error.Reason.Contains("root Slide body"),
            "ConnectSlide !yh was accepted");

        var mineRoot = CreateYellowNote(NotesTypeID.Def.Slide, true, false, false, 50, "!m");
        var yellowConnect = CreateYellowNote(NotesTypeID.Def.ConnectSlide, true, true, false, 51, "!m!y");
        mineRoot.child.Add(yellowConnect);
        yellowConnect.parent = null;
        Require(!NoteModifierChartLoader.TryValidateAndNormalizeYellow(
                "branch-conflict.ma2",
                new NoteDataList { mineRoot, yellowConnect },
                out warnings,
                out error)
                && error.Reason.Contains("Mine"),
            "Mine/Yellow Slide branch conflict was accepted");

        var orphan = CreateYellowNote(NotesTypeID.Def.ConnectSlide, false, true, false, 60, "!y");
        Require(!NoteModifierChartLoader.TryValidateAndNormalizeYellow(
                "orphan-yellow.ma2",
                new NoteDataList { orphan },
                out warnings,
                out error)
                && error.Reason.Contains("no owning Slide chain"),
            "orphan Yellow ConnectSlide was accepted");
    }

    private static void TestShlCommandContract()
    {
        var expectedNames = new[] { "SHL", "NMSHL", "BRSHL", "EXSHL", "BXSHL", "CNSHL" };
        for (var i = 0; i < expectedNames.Length; i++)
        {
            var record = (Ma2fileRecordID.Def)(ShlCommand.ShlRecordValue + i);
            Require(ShlCommand.IsRecord(record), expectedNames[i] + " record value was not recognized");
            Require(ShlCommand.GetRecordName(record) == expectedNames[i], expectedNames[i] + " record name mismatch");
        }

        Require(!ShlCommand.IsRecord((Ma2fileRecordID.Def)(ShlCommand.ShlRecordValue - 1)),
            "record before SHL range was accepted");
        Require(!ShlCommand.IsRecord((Ma2fileRecordID.Def)ShlCommand.RecordEndValue),
            "SHL End sentinel was accepted as a record");
        Require(ShlCommand.IsSlideType((SlideType)ShlCommand.SlideTypeValue), "Slide_SHL value was not recognized");
        Require(!ShlCommand.IsSlideType(SlideType.Slide_Fan), "Slide_Fan was recognized as Slide_SHL");

        int start;
        int end;
        string reason;
        Require(ShlCommand.TryValidatePositions("0", "0", out start, out end, out reason),
            "equal SHL positions were rejected: " + reason);
        Require(!ShlCommand.TryValidatePositions("0", "3", out start, out end, out reason)
                && reason.Contains("start == end"),
            "different SHL positions were accepted");
        Require(!ShlCommand.TryValidatePositions("A", "0", out start, out end, out reason)
                && reason.Contains("integers"),
            "non-integer SHL position was accepted");
    }

    private static patch_NoteData CreateNote(NotesTypeID.Def type, bool isMine, int ordinal, string tail)
    {
        return new patch_NoteData
        {
            type = new NotesTypeID(type),
            isMine = isMine,
            mineRecordOrdinal = ordinal,
            mineRawTail = tail,
            sourceRecordOrdinal = ordinal,
            sourceRawTail = tail
        };
    }

    private static patch_NoteData CreateYellowNote(
        NotesTypeID.Def type,
        bool isMine,
        bool isForceYellow,
        bool isForceYellowMovingStar,
        int ordinal,
        string tail)
    {
        var note = CreateNote(type, isMine, ordinal, tail);
        note.isForceYellow = isForceYellow;
        note.isForceYellowMovingStar = isForceYellowMovingStar;
        return note;
    }

    private static void AssertRejected(string line, string expectedReasonFragment)
    {
        var records = CreateRecords(line);
        var map = NoteModifierChartLoader.CreateTailMap();
        bool hasMine;
        bool hasForceYellow;
        NoteModifierChartError error;
        Require(!NoteModifierChartLoader.TryPrepare(
                "invalid.ma2",
                records,
                map,
                out hasMine,
                out hasForceYellow,
                out error),
            line + " was accepted");
        Require(error != null, line + " did not return an error");
        Require(error.RecordOrdinal == 1, line + " returned the wrong record ordinal");
        Require(error.Reason.IndexOf(expectedReasonFragment, StringComparison.OrdinalIgnoreCase) >= 0,
            line + " returned unexpected reason: " + error.Reason);
    }

    private static MA2RecordList CreateRecords(params string[] lines)
    {
        var records = new List<MA2Record>();
        for (var i = 0; i < lines.Length; i++)
        {
            var record = new MA2Record(lines[i]);
            Require(record.getType().isValid(), "invalid test record: " + lines[i]);
            records.Add(record);
        }

        return new MA2RecordList(records);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}

namespace Manager
{
    public class patch_NoteData : NoteData
    {
        public bool isMine;
        public int mineRecordOrdinal;
        public string mineRawTail;
        public bool isForceYellow;
        public bool isForceYellowMovingStar;
        public int sourceRecordOrdinal;
        public string sourceRawTail;
    }
}

namespace NoteFeatureSupport
{
    internal static class MineRuntime
    {
        internal static bool IsMine(NoteData note)
        {
            return note != null && ((patch_NoteData)note).isMine;
        }
    }
}
