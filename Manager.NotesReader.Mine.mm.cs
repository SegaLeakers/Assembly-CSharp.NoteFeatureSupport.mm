#pragma warning disable CS0626
using System.Collections.Generic;
using NoteFeatureSupport;

namespace Manager
{
    public class patch_NotesReader : NotesReader
    {
        private Dictionary<MA2Record, NoteModifierTailInfo> noteModifierTailMap;

        private Dictionary<MA2Record, NoteModifierTailInfo> __NoteModifierGetTailMap()
        {
            // MonoMod 会复制新增字段，但不会把字段初始化器注入目标类型的既有构造函数。
            if (noteModifierTailMap == null)
                noteModifierTailMap = NoteModifierChartLoader.CreateTailMap();
            return noteModifierTailMap;
        }

        protected extern bool orig_loadNote(MA2Record rec, int index, ref int noteIndex, ref int slideIndex);

        protected bool loadNote(MA2Record rec, int index, ref int noteIndex, ref int slideIndex)
        {
            var notes = GetNoteList();
            var countBefore = notes == null ? 0 : notes.Count;
            var tailMap = __NoteModifierGetTailMap();
            NoteModifierTailInfo tailInfo = null;
            var hasRecordInfo = !ReferenceEquals(rec, null) && tailMap.TryGetValue(rec, out tailInfo);
            var hasPrivateModifier = hasRecordInfo && tailInfo.HasPrivateModifier;
            var tailIndex = hasPrivateModifier ? rec.getType().getParamNum() : -1;
            string originalTail = null;

            if (hasPrivateModifier)
            {
                originalTail = rec._str[tailIndex];
                rec._str[tailIndex] = tailInfo.SanitizedTail;
            }

            bool result;
            try
            {
                result = orig_loadNote(rec, index, ref noteIndex, ref slideIndex);
            }
            finally
            {
                if (hasPrivateModifier)
                    rec._str[tailIndex] = originalTail;
            }

            if (result && notes != null && notes.Count > countBefore)
                __NoteModifierApplyTailInfo(notes, hasRecordInfo ? tailInfo : null);

            return result;
        }

        protected extern SlideType orig_ConvertMirrorSlide(SlideType slide);

        protected SlideType ConvertMirrorSlide(SlideType slide)
        {
            if (ShlCommand.IsSlideType(slide))
                return slide;

            return orig_ConvertMirrorSlide(slide);
        }

        private static void __NoteModifierApplyTailInfo(NoteDataList notes, NoteModifierTailInfo tailInfo)
        {
            var note = (patch_NoteData)(object)notes[notes.Count - 1];
            note.isMine = tailInfo != null && tailInfo.IsMine;
            note.isForceYellow = tailInfo != null && tailInfo.IsForceYellow;
            note.isForceYellowMovingStar = tailInfo != null && tailInfo.IsForceYellowMovingStar;
            note.sourceRecordOrdinal = tailInfo == null ? 0 : tailInfo.RecordOrdinal;
            note.sourceRawTail = tailInfo == null ? string.Empty : tailInfo.RawTail;

            if (!note.isMine)
            {
                // 每次装载都覆盖复用对象的元数据，避免依赖多个 patch 对 NoteData.clear 的包装顺序。
                note.mineRecordOrdinal = 0;
                note.mineRawTail = string.Empty;
                return;
            }

            note.mineRecordOrdinal = tailInfo.RecordOrdinal;
            note.mineRawTail = tailInfo.RawTail;
        }

        protected extern void orig_calcEach();

        protected void calcEach()
        {
            var notes = GetNoteList();
            if (notes == null)
            {
                orig_calcEach();
                return;
            }

            var removed = new List<MineNotePlacement>();
            for (var i = notes.Count - 1; i >= 0; i--)
            {
                if (!MineRuntime.IsMine(notes[i]))
                    continue;

                removed.Add(new MineNotePlacement(i, notes[i]));
                notes.RemoveAt(i);
            }

            try
            {
                orig_calcEach();
            }
            finally
            {
                removed.Sort((left, right) => left.Index.CompareTo(right.Index));
                for (var i = 0; i < removed.Count; i++)
                {
                    var placement = removed[i];
                    placement.Note.isEach = false;
                    placement.Note.indexEach = -1;
                    placement.Note.indexTouchGroup = -1;
                    placement.Note.parent = null;
                    placement.Note.eachChild.Clear();
                    notes.Insert(placement.Index, placement.Note);
                }
            }
        }

        private extern bool orig_loadMa2Main(string fileName, MA2RecordList records, LoadType loadType);

        private void __NoteFeatureRollbackChartLoad()
        {
            // 将所有 NoteFeature 拒谱路径收敛到一个组合点，供其它 loadMa2Main patch 同步回滚状态。
            MineRuntime.ClearTransientState();
            init(_playerID);
        }

        private bool loadMa2Main(string fileName, MA2RecordList records, LoadType loadType)
        {
            var tailMap = __NoteModifierGetTailMap();
            tailMap.Clear();
            var hasMine = false;
            var hasForceYellow = false;
            if (loadType == LoadType.LOAD_FULL)
            {
                ShlChartError shlError;
                if (!ShlChartLoader.TryValidate(fileName, records, out shlError))
                {
                    PatchLog.Error(shlError.ToString());
                    __NoteFeatureRollbackChartLoad();
                    return false;
                }

                NoteModifierChartError chartError;
                if (!NoteModifierChartLoader.TryPrepare(
                        fileName,
                        records,
                        tailMap,
                        out hasMine,
                        out hasForceYellow,
                        out chartError))
                {
                    PatchLog.Error(chartError.ToString());
                    __NoteFeatureRollbackChartLoad();
                    return false;
                }

                string resourceError = string.Empty;
                if (hasMine && !MineVisual.EnsureAvailable(out resourceError))
                {
                    PatchLog.ErrorOnce(
                        "mine-visual-unavailable",
                        $"[Mine] chart rejected: path={fileName}, record=0, type=RESOURCE, tail=<none>, reason={resourceError}");
                    __NoteFeatureRollbackChartLoad();
                    return false;
                }
            }

            var result = orig_loadMa2Main(fileName, records, loadType);
            if (!result || loadType != LoadType.LOAD_FULL)
                return result;
            if (!hasMine && !hasForceYellow)
                return true;

            if (hasMine)
            {
                MineChartError slideError;
                if (!MineChartLoader.TryNormalizeSlideChains(fileName, GetNoteList(), out slideError))
                {
                    PatchLog.Error(slideError.ToString());
                    __NoteFeatureRollbackChartLoad();
                    return false;
                }
            }

            if (hasForceYellow)
            {
                List<NoteModifierChartWarning> warnings;
                NoteModifierChartError yellowError;
                if (!NoteModifierChartLoader.TryValidateAndNormalizeYellow(
                        fileName,
                        GetNoteList(),
                        out warnings,
                        out yellowError))
                {
                    PatchLog.Error(yellowError.ToString());
                    __NoteFeatureRollbackChartLoad();
                    return false;
                }

                for (var i = 0; i < warnings.Count; i++)
                    PatchLog.Warning(warnings[i].ToString());
            }

            return true;
        }

        private readonly struct MineNotePlacement
        {
            internal MineNotePlacement(int index, NoteData note)
            {
                Index = index;
                Note = note;
            }

            internal int Index { get; }

            internal NoteData Note { get; }
        }
    }
}
