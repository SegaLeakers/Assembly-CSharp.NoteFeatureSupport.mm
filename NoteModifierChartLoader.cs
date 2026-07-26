using System;
using System.Collections.Generic;
using Manager;

namespace NoteFeatureSupport
{
    internal sealed class NoteModifierTailInfo
    {
        internal int RecordOrdinal;
        internal string RecordType;
        internal string RawTail;
        internal string SanitizedTail;
        internal bool IsMine;
        internal bool IsForceYellow;
        internal bool IsForceYellowMovingStar;

        internal bool HasPrivateModifier => IsMine || IsForceYellow || IsForceYellowMovingStar;
    }

    internal sealed class NoteModifierChartError
    {
        internal string ChartPath;
        internal int RecordOrdinal;
        internal string RecordType;
        internal string RawTail;
        internal string Reason;

        public override string ToString()
        {
            return $"[NoteModifier] chart rejected: path={ChartPath}, record={RecordOrdinal}, type={RecordType}, tail={RawTail}, reason={Reason}";
        }
    }

    internal sealed class NoteModifierChartWarning
    {
        internal string ChartPath;
        internal int HeadRecordOrdinal;
        internal int SlideRecordOrdinal;

        public override string ToString()
        {
            return $"[Yellow] legacy MA2 compatibility: path={ChartPath}, headRecord={HeadRecordOrdinal}, slideRecord={SlideRecordOrdinal}, reason=visible Yellow star head has no branch-local !yh; inferred Yellow moving star for the first branch";
        }
    }

    internal static class NoteModifierChartLoader
    {
        internal static Dictionary<MA2Record, NoteModifierTailInfo> CreateTailMap()
        {
            return new Dictionary<MA2Record, NoteModifierTailInfo>(ReferenceEqualityComparer<MA2Record>.Instance);
        }

        internal static bool TryPrepare(
            string chartPath,
            MA2RecordList records,
            Dictionary<MA2Record, NoteModifierTailInfo> tails,
            out bool hasMine,
            out bool hasForceYellow,
            out NoteModifierChartError error)
        {
            hasMine = false;
            hasForceYellow = false;
            error = null;
            tails.Clear();

            if (records == null)
                return true;

            for (var recordIndex = 0; recordIndex < records.Count; recordIndex++)
            {
                var record = records[recordIndex];
                if (ReferenceEquals(record, null) || record._str == null)
                    continue;

                var recordType = record.getType().getEnumName();
                var category = record.getType().getCategory();
                var markerField = -1;
                var markerInMultipleFields = false;
                for (var fieldIndex = 0; fieldIndex < record._str.Count; fieldIndex++)
                {
                    var field = record._str[fieldIndex];
                    if (field == null || field.IndexOf('!') < 0)
                        continue;

                    if (markerField >= 0 && markerField != fieldIndex)
                        markerInMultipleFields = true;
                    else
                        markerField = fieldIndex;
                }

                if (category != Ma2Category.MA2_Note)
                {
                    if (markerField >= 0)
                    {
                        error = CreateError(
                            chartPath,
                            recordIndex,
                            recordType,
                            record._str[markerField],
                            "private note modifiers are only valid on MA2 note records");
                        return false;
                    }

                    continue;
                }

                var tailIndex = record.getType().getParamNum();
                var rawTail = record._str.Count > tailIndex ? record._str[tailIndex] ?? string.Empty : string.Empty;
                var markerValue = markerField >= 0 && markerField < record._str.Count
                    ? record._str[markerField] ?? string.Empty
                    : rawTail;
                var info = new NoteModifierTailInfo
                {
                    RecordOrdinal = recordIndex + 1,
                    RecordType = recordType,
                    RawTail = rawTail,
                    SanitizedTail = rawTail
                };

                if (markerField >= 0)
                {
                    if (markerInMultipleFields || record._str.Count != tailIndex + 1 || markerField != tailIndex)
                    {
                        error = CreateError(
                            chartPath,
                            recordIndex,
                            recordType,
                            markerValue,
                            "private note modifiers must appear in the single final tab-separated field");
                        return false;
                    }

                    NoteModifierTailParseResult parsed;
                    string reason;
                    if (!NoteModifierTailParser.TryParse(rawTail, out parsed, out reason) || !parsed.HasPrivateModifier)
                    {
                        error = CreateError(chartPath, recordIndex, recordType, rawTail, reason);
                        return false;
                    }

                    info.SanitizedTail = parsed.SanitizedTail;
                    info.IsMine = parsed.IsMine;
                    info.IsForceYellow = parsed.IsForceYellow;
                    info.IsForceYellowMovingStar = parsed.IsForceYellowMovingStar;
                    hasMine |= parsed.IsMine;
                    hasForceYellow |= parsed.IsForceYellow || parsed.IsForceYellowMovingStar;
                }

                tails.Add(record, info);
            }

            return true;
        }

        internal static bool TryValidateAndNormalizeYellow(
            string chartPath,
            NoteDataList notes,
            out List<NoteModifierChartWarning> warnings,
            out NoteModifierChartError error)
        {
            warnings = new List<NoteModifierChartWarning>();
            error = null;
            if (notes == null)
                return true;

            for (var i = 0; i < notes.Count; i++)
            {
                var note = notes[i];
                if (note == null)
                    continue;

                var metadata = GetMetadata(note);
                var hasYellow = metadata.isForceYellow || metadata.isForceYellowMovingStar;
                if (!hasYellow)
                    continue;

                if (IsBreak(note))
                {
                    error = CreateNoteError(chartPath, note, "Force Yellow cannot coexist with Break");
                    return false;
                }

                if (!IsSupportedYellowType(note.type))
                {
                    error = CreateNoteError(chartPath, note, "Force Yellow is not supported on this note type");
                    return false;
                }

                if (metadata.isMine)
                {
                    error = CreateNoteError(chartPath, note, "Force Yellow cannot coexist with Mine");
                    return false;
                }

                if (metadata.isForceYellowMovingStar && (!note.type.isSlide() || note.type.isConnectSlide()))
                {
                    error = CreateNoteError(chartPath, note, "!yh is only valid on a root Slide body record");
                    return false;
                }
            }

            var ownedConnectSegments = new HashSet<NoteData>(ReferenceEqualityComparer<NoteData>.Instance);
            for (var i = 0; i < notes.Count; i++)
            {
                var root = notes[i];
                if (root == null || !root.type.isSlide() || root.type.isConnectSlide())
                    continue;

                var parent = root.parent;
                var visibleRoot = parent != null && parent.type.isStar() && ReferenceEquals(FindFirstRoot(parent), root);
                if (visibleRoot)
                {
                    var headMetadata = GetMetadata(parent);
                    var rootMetadata = GetMetadata(root);
                    if (rootMetadata.isForceYellowMovingStar && !headMetadata.isForceYellow)
                    {
                        error = CreateNoteError(
                            chartPath,
                            root,
                            $"first visible Slide branch has !yh but star head record {headMetadata.sourceRecordOrdinal} has no !y");
                        return false;
                    }

                    if (headMetadata.isForceYellow && !rootMetadata.isForceYellowMovingStar)
                    {
                        rootMetadata.isForceYellowMovingStar = true;
                        warnings.Add(new NoteModifierChartWarning
                        {
                            ChartPath = chartPath ?? string.Empty,
                            HeadRecordOrdinal = headMetadata.sourceRecordOrdinal,
                            SlideRecordOrdinal = rootMetadata.sourceRecordOrdinal
                        });
                    }
                }

                var branchMine = false;
                var branchYellow = false;
                var branchBreak = false;
                NoteData yellowSource = null;
                NoteData mineSource = null;
                NoteData breakSource = null;

                if (visibleRoot)
                    AccumulateBranchState(parent, ref branchMine, ref branchYellow, ref branchBreak, ref yellowSource, ref mineSource, ref breakSource);
                AccumulateBranchState(root, ref branchMine, ref branchYellow, ref branchBreak, ref yellowSource, ref mineSource, ref breakSource);

                var pending = new Stack<NoteData>();
                PushConnectChildren(root, pending);
                while (pending.Count != 0)
                {
                    var child = pending.Pop();
                    if (!ownedConnectSegments.Add(child))
                        continue;

                    AccumulateBranchState(child, ref branchMine, ref branchYellow, ref branchBreak, ref yellowSource, ref mineSource, ref breakSource);
                    PushConnectChildren(child, pending);
                }

                if (branchYellow && branchMine)
                {
                    var source = yellowSource ?? mineSource ?? root;
                    error = CreateNoteError(chartPath, source, "Force Yellow cannot coexist with Mine in the same Slide branch");
                    return false;
                }

                if (branchYellow && branchBreak)
                {
                    var source = yellowSource ?? breakSource ?? root;
                    error = CreateNoteError(chartPath, source, "Force Yellow cannot coexist with Break in the same Slide branch");
                    return false;
                }
            }

            for (var i = 0; i < notes.Count; i++)
            {
                var note = notes[i];
                if (note == null)
                    continue;

                var metadata = GetMetadata(note);
                if (note.type.isConnectSlide()
                    && (metadata.isForceYellow || metadata.isForceYellowMovingStar)
                    && !ownedConnectSegments.Contains(note))
                {
                    error = CreateNoteError(chartPath, note, "Force Yellow ConnectSlide segment has no owning Slide chain");
                    return false;
                }
            }

            NormalizeNaturalEach(notes);
            return true;
        }

        private static void NormalizeNaturalEach(NoteDataList notes)
        {
            for (var i = 0; i < notes.Count; i++)
            {
                var note = notes[i];
                if (note == null || !note.isEach || note.type.isAllSlide())
                    continue;

                var metadata = GetMetadata(note);
                if (!metadata.isForceYellow)
                    continue;

                metadata.isForceYellow = false;
                if (!note.type.isStar())
                    continue;

                var firstRoot = FindFirstRoot(note);
                if (firstRoot != null)
                    GetMetadata(firstRoot).isForceYellowMovingStar = false;
            }
        }

        private static NoteData FindFirstRoot(NoteData star)
        {
            if (star == null || star.child == null)
                return null;

            for (var i = 0; i < star.child.Count; i++)
            {
                var child = star.child[i];
                if (child != null && child.type.isSlide() && !child.type.isConnectSlide())
                    return child;
            }

            return null;
        }

        private static void PushConnectChildren(NoteData note, Stack<NoteData> pending)
        {
            if (note == null || note.child == null)
                return;

            for (var i = 0; i < note.child.Count; i++)
            {
                var child = note.child[i];
                if (child != null && child.type.isConnectSlide())
                    pending.Push(child);
            }
        }

        private static void AccumulateBranchState(
            NoteData note,
            ref bool branchMine,
            ref bool branchYellow,
            ref bool branchBreak,
            ref NoteData yellowSource,
            ref NoteData mineSource,
            ref NoteData breakSource)
        {
            var metadata = GetMetadata(note);
            if (metadata.isMine)
            {
                branchMine = true;
                if (mineSource == null)
                    mineSource = note;
            }

            if (metadata.isForceYellow || metadata.isForceYellowMovingStar)
            {
                branchYellow = true;
                if (yellowSource == null)
                    yellowSource = note;
            }

            if (IsBreak(note))
            {
                branchBreak = true;
                if (breakSource == null)
                    breakSource = note;
            }
        }

        private static bool IsSupportedYellowType(NotesTypeID type)
        {
            switch (type.getEnum())
            {
                case NotesTypeID.Def.Tap:
                case NotesTypeID.Def.ExTap:
                case NotesTypeID.Def.Hold:
                case NotesTypeID.Def.ExHold:
                case NotesTypeID.Def.Slide:
                case NotesTypeID.Def.ExSlide:
                case NotesTypeID.Def.Star:
                case NotesTypeID.Def.ExStar:
                case NotesTypeID.Def.TouchTap:
                case NotesTypeID.Def.TouchHold:
                case NotesTypeID.Def.ConnectSlide:
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsBreak(NoteData note)
        {
            return note != null && (note.type.isBreak() || note.type.isExBreak());
        }

        private static patch_NoteData GetMetadata(NoteData note)
        {
            return (patch_NoteData)(object)note;
        }

        private static NoteModifierChartError CreateError(
            string chartPath,
            int zeroBasedRecordIndex,
            string recordType,
            string rawTail,
            string reason)
        {
            return new NoteModifierChartError
            {
                ChartPath = chartPath ?? string.Empty,
                RecordOrdinal = zeroBasedRecordIndex + 1,
                RecordType = recordType ?? string.Empty,
                RawTail = rawTail ?? string.Empty,
                Reason = string.IsNullOrEmpty(reason) ? "invalid private note modifier tail" : reason
            };
        }

        private static NoteModifierChartError CreateNoteError(string chartPath, NoteData note, string reason)
        {
            var metadata = GetMetadata(note);
            return new NoteModifierChartError
            {
                ChartPath = chartPath ?? string.Empty,
                RecordOrdinal = metadata.sourceRecordOrdinal,
                RecordType = note.type.getEnumName(),
                RawTail = metadata.sourceRawTail ?? string.Empty,
                Reason = reason ?? string.Empty
            };
        }
    }
}
