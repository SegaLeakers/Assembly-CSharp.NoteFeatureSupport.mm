using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Mai2.Mai2Cue;
using MAI2.Util;
using DB;
using Manager;
using Monitor;
using UnityEngine;

namespace NoteFeatureSupport
{
    internal static class MineRuntime
    {
        private sealed class RuntimeBinding
        {
            internal bool IsMine;
            internal GameScoreList Score;
            internal int MonitorId;
            internal int NoteIndex;
            internal bool HasOutcome;
            internal NoteJudge.ETiming FinalTiming;
            internal NoteScore.EScoreType Kind;
            internal MineResultSource OutcomeSource;
            internal bool FeedbackEmitted;
            internal bool PlayerTriggered;
            internal MineCompletionSource CompletionSource;
        }

        private static readonly Dictionary<GameScoreList, HashSet<int>> MineScoreIndices =
            new Dictionary<GameScoreList, HashSet<int>>(ReferenceEqualityComparer<GameScoreList>.Instance);

        private static readonly Dictionary<object, RuntimeBinding> RuntimeBindings =
            new Dictionary<object, RuntimeBinding>(ReferenceEqualityComparer<object>.Instance);

        [ThreadStatic]
        private static int feedbackSuppressionDepth;

        [ThreadStatic]
        private static MineCompletionSource noteCheckSource;

        [ThreadStatic]
        private static int frameAdvanceSuppressionDepth;

        [ThreadStatic]
        private static MineResultSource resultSource;

        [ThreadStatic]
        private static GameScoreList resultScore;

        [ThreadStatic]
        private static int resultIndex;

        [ThreadStatic]
        private static object resultRuntimeObject;

        internal static bool FeedbackSuppressed => feedbackSuppressionDepth > 0;

        internal static bool ForceMineAutoPlay => noteCheckSource == MineCompletionSource.Automatic;

        internal static bool ForceMineManualPlay => noteCheckSource == MineCompletionSource.Player;

        internal static bool SuppressFrameAdvance => frameAdvanceSuppressionDepth > 0;

        internal static bool IsMine(NoteData note)
        {
            return note != null && ((patch_NoteData)(object)note).isMine;
        }

        internal static bool IsMine(object runtimeObject)
        {
            RuntimeBinding binding;
            return runtimeObject != null
                && RuntimeBindings.TryGetValue(runtimeObject, out binding)
                && binding.IsMine;
        }

        internal static void RegisterScore(GameScoreList score, int monitorId)
        {
            if (score == null)
                return;

            ResetScore(score);
            var indices = new HashSet<int>();
            try
            {
                var notes = NotesManager.Instance(monitorId).getReader().GetNoteList();
                if (notes != null)
                {
                    for (var i = 0; i < notes.Count; i++)
                    {
                        if (IsMine(notes[i]))
                            indices.Add(notes[i].indexNote);
                    }
                }
            }
            catch (Exception exception)
            {
                PatchLog.ErrorOnce(
                    "mine-score-registration",
                    $"[Mine] failed to register score note map for monitor={monitorId}: {exception.GetType().Name}: {exception.Message}");
            }

            MineScoreIndices[score] = indices;
        }

        internal static void BindRuntime(object runtimeObject, NoteData note, int monitorId, int noteIndex)
        {
            if (runtimeObject == null)
                return;

            RuntimeBinding binding;
            if (!RuntimeBindings.TryGetValue(runtimeObject, out binding))
            {
                binding = new RuntimeBinding();
                RuntimeBindings.Add(runtimeObject, binding);
            }

            binding.IsMine = IsMine(note);
            binding.MonitorId = monitorId;
            binding.NoteIndex = noteIndex;
            binding.Score = null;
            binding.HasOutcome = false;
            binding.FinalTiming = NoteJudge.ETiming.End;
            binding.Kind = NoteScore.EScoreType.End;
            binding.OutcomeSource = MineResultSource.None;
            binding.FeedbackEmitted = false;
            binding.PlayerTriggered = false;
            binding.CompletionSource = MineCompletionSource.None;

            if (!binding.IsMine)
                return;

            try
            {
                binding.Score = Singleton<GamePlayManager>.Instance.GetGameScore(monitorId);
                if (binding.Score != null)
                {
                    HashSet<int> indices;
                    if (!MineScoreIndices.TryGetValue(binding.Score, out indices))
                    {
                        indices = new HashSet<int>();
                        MineScoreIndices.Add(binding.Score, indices);
                    }

                    indices.Add(noteIndex);
                }
            }
            catch (Exception exception)
            {
                PatchLog.ErrorOnce(
                    "mine-runtime-binding",
                    $"[Mine] failed to bind monitor={monitorId}, note={noteIndex}: {exception.GetType().Name}: {exception.Message}");
            }

            PatchLog.WriteLine($"[Mine] bind monitor={monitorId}, note={noteIndex}");
        }

        internal static void BindRuntimeFromIndex(object runtimeObject, int monitorId, int noteIndex)
        {
            try
            {
                var notes = NotesManager.Instance(monitorId).getReader().GetNoteList();
                NoteData note = null;
                if (notes != null && noteIndex >= 0 && noteIndex < notes.Count)
                {
                    var indexedNote = notes[noteIndex];
                    if (indexedNote != null && indexedNote.indexNote == noteIndex)
                        note = indexedNote;
                }

                if (note == null && notes != null)
                {
                    for (var i = 0; i < notes.Count; i++)
                    {
                        if (notes[i] != null && notes[i].indexNote == noteIndex)
                        {
                            note = notes[i];
                            break;
                        }
                    }
                }

                if (note == null)
                {
                    PatchLog.ErrorOnce(
                        $"mine-runtime-note-lookup-{monitorId}-{noteIndex}",
                        $"[Mine] failed to find NoteData for runtime binding: monitor={monitorId}, note={noteIndex}");
                    return;
                }

                BindRuntime(runtimeObject, note, monitorId, noteIndex);
            }
            catch (Exception exception)
            {
                PatchLog.ErrorOnce(
                    $"mine-runtime-note-lookup-{monitorId}-{noteIndex}",
                    $"[Mine] failed to resolve NoteData for runtime binding: monitor={monitorId}, note={noteIndex}, " +
                    $"reason={exception.GetType().Name}: {exception.Message}");
            }
        }

        internal static void ResetScore(GameScoreList score)
        {
            if (score == null)
                return;

            MineScoreIndices.Remove(score);
            var staleObjects = new List<object>();
            foreach (var pair in RuntimeBindings)
            {
                if (pair.Value.Score == score)
                    staleObjects.Add(pair.Key);
            }

            for (var i = 0; i < staleObjects.Count; i++)
            {
                MineVisual.Clear(staleObjects[i] as MonoBehaviour);
                RuntimeBindings.Remove(staleObjects[i]);
            }
        }

        internal static bool IsMineScore(GameScoreList score, int noteIndex)
        {
            HashSet<int> indices;
            return score != null
                && MineScoreIndices.TryGetValue(score, out indices)
                && indices.Contains(noteIndex);
        }

        internal static bool HasCompletionSource(object runtimeObject)
        {
            RuntimeBinding binding;
            return runtimeObject != null
                && RuntimeBindings.TryGetValue(runtimeObject, out binding)
                && binding.IsMine
                && binding.CompletionSource != MineCompletionSource.None;
        }

        internal static void MarkPlayerTriggered(object runtimeObject)
        {
            RuntimeBinding binding;
            if (runtimeObject != null
                && RuntimeBindings.TryGetValue(runtimeObject, out binding)
                && binding.IsMine)
            {
                binding.PlayerTriggered = true;
            }
        }

        internal static void ObserveCompletion(
            object runtimeObject,
            NoteJudge.ETiming before,
            NoteJudge.ETiming after,
            MineCompletionSource source)
        {
            RuntimeBinding binding;
            if (runtimeObject == null
                || before != NoteJudge.ETiming.End
                || after == NoteJudge.ETiming.End
                || source == MineCompletionSource.None
                || !RuntimeBindings.TryGetValue(runtimeObject, out binding)
                || !binding.IsMine
                || binding.CompletionSource != MineCompletionSource.None)
            {
                return;
            }

            binding.CompletionSource = source;
        }

        internal static void ObserveRequiredCompletion(
            object runtimeObject,
            bool beforeComplete,
            bool afterComplete,
            MineCompletionSource source)
        {
            RuntimeBinding binding;
            if (runtimeObject == null
                || beforeComplete
                || !afterComplete
                || source == MineCompletionSource.None
                || !RuntimeBindings.TryGetValue(runtimeObject, out binding)
                || !binding.IsMine
                || binding.CompletionSource != MineCompletionSource.None)
            {
                return;
            }

            binding.CompletionSource = source;
        }

        internal static MineScope EnterPlayerNoteCheck(object runtimeObject)
        {
            var scope = CaptureScope();
            RuntimeBinding binding;
            if (runtimeObject == null
                || !RuntimeBindings.TryGetValue(runtimeObject, out binding)
                || !binding.IsMine)
            {
                return scope;
            }

            resultSource = MineResultSource.Live;
            resultScore = binding.Score;
            resultIndex = binding.NoteIndex;
            resultRuntimeObject = runtimeObject;
            feedbackSuppressionDepth++;
            noteCheckSource = MineCompletionSource.Player;
            frameAdvanceSuppressionDepth++;
            return scope;
        }

        internal static MineScope EnterAutomaticNoteCheck(object runtimeObject)
        {
            var scope = CaptureScope();
            RuntimeBinding binding;
            if (runtimeObject == null
                || !RuntimeBindings.TryGetValue(runtimeObject, out binding)
                || !binding.IsMine)
            {
                return scope;
            }

            resultSource = MineResultSource.Live;
            resultScore = binding.Score;
            resultIndex = binding.NoteIndex;
            resultRuntimeObject = runtimeObject;
            feedbackSuppressionDepth++;
            noteCheckSource = MineCompletionSource.Automatic;
            return scope;
        }

        internal static MineScope EnterFeedback(object runtimeObject)
        {
            var scope = CaptureScope();
            RuntimeBinding binding;
            if (runtimeObject == null
                || !RuntimeBindings.TryGetValue(runtimeObject, out binding)
                || !binding.IsMine)
            {
                return scope;
            }

            feedbackSuppressionDepth++;
            if (resultSource == MineResultSource.None)
            {
                resultSource = MineResultSource.Live;
                resultScore = binding.Score;
                resultIndex = binding.NoteIndex;
                resultRuntimeObject = runtimeObject;
            }

            return scope;
        }

        internal static MineScope EnterForcedTimeout(int monitorId, NoteData note)
        {
            var scope = CaptureScope();
            if (!IsMine(note))
                return scope;

            resultSource = MineResultSource.ForcedTimeout;
            resultScore = GetScore(monitorId);
            resultIndex = note.indexNote;
            resultRuntimeObject = null;
            feedbackSuppressionDepth++;
            return scope;
        }

        internal static MineScope EnterNaturalFinish(GameScoreList score)
        {
            var scope = CaptureScope();
            resultSource = MineResultSource.NaturalFinish;
            resultScore = score;
            resultIndex = -1;
            resultRuntimeObject = null;
            return scope;
        }

        internal static MineScope EnterVisibleMineFeedback()
        {
            var scope = CaptureScope();
            feedbackSuppressionDepth = 0;
            return scope;
        }

        internal static void Exit(MineScope scope)
        {
            feedbackSuppressionDepth = scope.FeedbackDepth;
            noteCheckSource = scope.NoteCheckSource;
            frameAdvanceSuppressionDepth = scope.FrameAdvanceDepth;
            resultSource = scope.ResultSource;
            resultScore = scope.ResultScore;
            resultIndex = scope.ResultIndex;
            resultRuntimeObject = scope.ResultRuntimeObject;
        }

        internal static bool TryConvertResult(
            GameScoreList score,
            int noteIndex,
            NoteJudge.ETiming original,
            out NoteJudge.ETiming mapped)
        {
            mapped = original;
            var targetMatches = resultSource == MineResultSource.NaturalFinish
                ? resultScore == score
                : resultScore == score && resultIndex == noteIndex;
            if (!MinePolicyCore.ShouldConvert(IsMineScore(score, noteIndex), resultSource, targetMatches))
                return false;

            var completionSource = noteCheckSource;
            var playerTriggered = false;
            RuntimeBinding binding;
            if (resultRuntimeObject != null
                && RuntimeBindings.TryGetValue(resultRuntimeObject, out binding)
                && binding.IsMine
                && binding.Score == score
                && binding.NoteIndex == noteIndex)
            {
                if (resultSource == MineResultSource.Live
                    && noteCheckSource == MineCompletionSource.Player
                    && original != NoteJudge.ETiming.TooLate)
                {
                    binding.PlayerTriggered = true;
                }

                playerTriggered = binding.PlayerTriggered;
                if (binding.CompletionSource != MineCompletionSource.None)
                    completionSource = binding.CompletionSource;
            }

            mapped = (NoteJudge.ETiming)MinePolicyCore.ResolveTiming(
                resultSource,
                completionSource,
                playerTriggered,
                (int)original,
                (int)NoteJudge.ETiming.TooLate,
                (int)NoteJudge.ETiming.Critical);
            PatchLog.WriteLine(
                $"[Mine] result source={resultSource}, completion={completionSource}, playerTriggered={playerTriggered}, "
                + $"score={RuntimeHelpers.GetHashCode(score)}, index={noteIndex}, original={original}, mapped={mapped}");
            return true;
        }

        internal static void RecordResult(
            GameScoreList score,
            int noteIndex,
            NoteScore.EScoreType kind,
            bool converted)
        {
            if (!converted || resultRuntimeObject == null)
                return;

            RuntimeBinding binding;
            if (!RuntimeBindings.TryGetValue(resultRuntimeObject, out binding)
                || !binding.IsMine
                || binding.Score != score
                || binding.NoteIndex != noteIndex)
            {
                return;
            }

            try
            {
                binding.HasOutcome = true;
                binding.FinalTiming = (NoteJudge.ETiming)score.GetScoreAt(noteIndex).Timing;
                binding.Kind = kind;
                binding.OutcomeSource = resultSource;
            }
            catch (Exception exception)
            {
                PatchLog.ErrorOnce(
                    "mine-result-recording",
                    $"[Mine] failed to record final result for note={noteIndex}: {exception.GetType().Name}: {exception.Message}");
            }
        }

        internal static bool TryBeginLiveMiss(object runtimeObject)
        {
            RuntimeBinding binding;
            if (runtimeObject == null
                || !RuntimeBindings.TryGetValue(runtimeObject, out binding)
                || !binding.IsMine
                || !binding.HasOutcome
                || !MinePolicyCore.ShouldEmitLiveMiss(
                    binding.OutcomeSource,
                    binding.CompletionSource,
                    binding.PlayerTriggered,
                    (int)binding.FinalTiming,
                    (int)NoteJudge.ETiming.TooLate)
                || binding.FeedbackEmitted
                || binding.Score == null
                || binding.Score.IsTrackSkip)
            {
                return false;
            }

            binding.FeedbackEmitted = true;
            PlayMissSound(binding.MonitorId, binding.Kind);
            return true;
        }

        internal static void ApplyVisual(MonoBehaviour note, bool mine, GameObject suppressedOverlay = null)
        {
            MineVisual.Apply(note, mine, suppressedOverlay);
        }

        internal static void PrepareRuntime(MonoBehaviour note)
        {
            if (note == null)
                return;

            MineVisual.Clear(note);
            RuntimeBindings.Remove(note);
        }

        internal static void ReleaseRuntime(MonoBehaviour note)
        {
            if (note == null)
                return;

            MineVisual.Clear(note);
            RuntimeBindings.Remove(note);
        }

        internal static void ClearTransientState()
        {
            MineVisual.ClearAll();
            RuntimeBindings.Clear();
            MineScoreIndices.Clear();
            feedbackSuppressionDepth = 0;
            noteCheckSource = MineCompletionSource.None;
            frameAdvanceSuppressionDepth = 0;
            resultSource = MineResultSource.None;
            resultScore = null;
            resultIndex = -1;
            resultRuntimeObject = null;
        }

        internal readonly struct MineScope
        {
            internal MineScope(
                int feedbackDepth,
                MineCompletionSource sourceKind,
                int frameAdvanceDepth,
                MineResultSource source,
                GameScoreList score,
                int index,
                object runtimeObject)
            {
                FeedbackDepth = feedbackDepth;
                NoteCheckSource = sourceKind;
                FrameAdvanceDepth = frameAdvanceDepth;
                ResultSource = source;
                ResultScore = score;
                ResultIndex = index;
                ResultRuntimeObject = runtimeObject;
            }

            internal int FeedbackDepth { get; }
            internal MineCompletionSource NoteCheckSource { get; }
            internal int FrameAdvanceDepth { get; }
            internal MineResultSource ResultSource { get; }
            internal GameScoreList ResultScore { get; }
            internal int ResultIndex { get; }
            internal object ResultRuntimeObject { get; }
        }

        private static MineScope CaptureScope()
        {
            return new MineScope(
                feedbackSuppressionDepth,
                noteCheckSource,
                frameAdvanceSuppressionDepth,
                resultSource,
                resultScore,
                resultIndex,
                resultRuntimeObject);
        }

        private static GameScoreList GetScore(int monitorId)
        {
            try
            {
                return Singleton<GamePlayManager>.Instance.GetGameScore(monitorId);
            }
            catch
            {
                return null;
            }
        }

        private static void PlayMissSound(int monitorId, NoteScore.EScoreType kind)
        {
            try
            {
                var score = GetScore(monitorId);
                if (score == null)
                    return;

                var volume = score.UserOption.TapHoldVolume;
                switch (kind)
                {
                    case NoteScore.EScoreType.Break:
                        volume = score.UserOption.BreakVolume;
                        break;
                    case NoteScore.EScoreType.Slide:
                        volume = score.UserOption.SlideVolume;
                        break;
                    case NoteScore.EScoreType.Touch:
                        volume = score.UserOption.TouchVolume;
                        break;
                }

                if (volume != 0)
                    SoundManager.PlayGameSE(Cue.SE_GAME_TOUCH_HOLD_MISS, monitorId, volume.GetValue());
            }
            catch (Exception exception)
            {
                PatchLog.ErrorOnce(
                    "mine-miss-sound",
                    $"[Mine] failed to play native MISS cue for monitor={monitorId}: {exception.GetType().Name}: {exception.Message}");
            }
        }
    }
}
