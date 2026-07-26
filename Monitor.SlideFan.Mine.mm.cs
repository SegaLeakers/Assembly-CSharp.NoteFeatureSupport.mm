#pragma warning disable CS0626, CS0649
using System.Collections.Generic;
using Manager;
using NoteFeatureSupport;
using UnityEngine;

namespace Monitor
{
    public class patch_SlideFan : SlideFan
    {
        private readonly List<SlideManager.HitArea>[] _hitAreaList;

        private readonly int[] _hitIndex;

        private Color[] _laneColor;

        private Color _defaultColor;

        private SpriteRenderer[] _spriteLines;

        public extern void orig_Initialize(NoteData note);

        public void Initialize(NoteData note)
        {
            MineRuntime.PrepareRuntime(this);
            orig_Initialize(note);
            MineRuntime.BindRuntime(this, note, MonitorId, NoteIndex);
            MineRuntime.ApplyVisual(this, MineRuntime.IsMine(this));
            __ApplyForceYellowAppearance(note);
        }

        private void __ApplyForceYellowAppearance(NoteData note)
        {
            if (note == null || BreakFlag || !ForceYellowRuntime.HasAny(note))
                return;

            var movingStarYellow = note.isEach || ForceYellowRuntime.IsForceYellowMovingStar(note);
            SetEach(movingStarYellow);
            EachFlag = note.isEach;

            var pathYellow = note.isEach || ForceYellowRuntime.IsForceYellow(note);
            _defaultColor = _laneColor[pathYellow ? 1 : 0];
            for (var i = 0; i < _spriteLines.Length; i++)
            {
                var color = _defaultColor;
                color.a = _spriteLines[i].color.a;
                _spriteLines[i].color = color;
            }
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
