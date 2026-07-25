#pragma warning disable CS0626, CS0649
using System.Collections.Generic;
using Manager;
using NoteFeatureSupport;

namespace Monitor
{
    public class patch_SlideFan : SlideFan
    {
        private readonly List<SlideManager.HitArea>[] _hitAreaList;

        private readonly int[] _hitIndex;

        public extern void orig_Initialize(NoteData note);

        public void Initialize(NoteData note)
        {
            MineRuntime.PrepareRuntime(this);
            orig_Initialize(note);
            MineRuntime.BindRuntime(this, note, MonitorId, NoteIndex);
            MineRuntime.ApplyVisual(this, MineRuntime.IsMine(this));
        }

        protected extern void orig_NoteCheck();

        protected void NoteCheck()
        {
            if (!MineRuntime.IsMine(this))
            {
                orig_NoteCheck();
            }
            else
            {
                if (!MineRuntime.HasCompletionSource(this))
                {
                    var beforeComplete = __MineIsRequiredRegionComplete();
                    var before = GetJudgeResult();
                    var playerScope = MineRuntime.EnterPlayerNoteCheck(this);
                    try
                    {
                        orig_NoteCheck();
                    }
                    finally
                    {
                        MineRuntime.Exit(playerScope);
                    }

                    MineRuntime.ObserveRequiredCompletion(
                        this,
                        beforeComplete,
                        __MineIsRequiredRegionComplete(),
                        MineCompletionSource.Player);
                    MineRuntime.ObserveCompletion(this, before, GetJudgeResult(), MineCompletionSource.Player);
                }

                if (MineRuntime.IsMine(this) && !IsEnd())
                {
                    var automaticBefore = GetJudgeResult();
                    var automaticScope = MineRuntime.EnterAutomaticNoteCheck(this);
                    try
                    {
                        orig_NoteCheck();
                    }
                    finally
                    {
                        MineRuntime.Exit(automaticScope);
                    }

                    MineRuntime.ObserveCompletion(this, automaticBefore, GetJudgeResult(), MineCompletionSource.Automatic);
                }
            }

            if (IsEnd())
            {
                try
                {
                    if (MineRuntime.TryBeginLiveMiss(this))
                    {
                        var feedbackScope = MineRuntime.EnterVisibleMineFeedback();
                        try
                        {
                            JudgeObj.Initialize(
                                NoteJudge.ETiming.TooLate,
                                JudgeTimingDiffMsec,
                                NotesType.isBreak() || NotesType.isExBreak());
                        }
                        finally
                        {
                            MineRuntime.Exit(feedbackScope);
                        }
                    }
                }
                finally
                {
                    MineRuntime.ReleaseRuntime(this);
                }
            }
        }

        private bool __MineIsRequiredRegionComplete()
        {
            for (var lane = 0; lane < 3; lane++)
            {
                if (_hitIndex[lane] < _hitAreaList[lane].Count)
                    return false;
            }

            return true;
        }
    }
}
