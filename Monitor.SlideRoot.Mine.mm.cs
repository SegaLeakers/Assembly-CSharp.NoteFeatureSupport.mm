#pragma warning disable CS0626, CS0649
using System.Collections.Generic;
using MAI2.Util;
using Manager;
using NoteFeatureSupport;
using Process;
using UnityEngine;

namespace Monitor
{
    public class patch_SlideRoot : SlideRoot
    {
        private List<SlideManager.HitArea> _hitAreaList;

        private int _hitIndex;

        private List<SpriteRenderer> _spriteRenders;

        private List<List<Vector4>> _slideVecListList;

        public extern void orig_Initialize(NoteData note);

        public void Initialize(NoteData note)
        {
            MineRuntime.PrepareRuntime(this);
            orig_Initialize(note);
            MineRuntime.BindRuntime(this, note, MonitorId, NoteIndex);
            if (GetType() == typeof(SlideRoot))
            {
                MineRuntime.ApplyVisual(this, MineRuntime.IsMine(this));
                __ApplyForceYellowAppearance(note);
            }
        }

        private void __ApplyForceYellowAppearance(NoteData note)
        {
            if (note == null || BreakFlag)
                return;

            var movingStarYellow = note.isEach || ForceYellowRuntime.IsForceYellowMovingStar(note);
            SpriteRender.sprite = movingStarYellow
                ? GameNoteImageContainer.EachStar[(int)Singleton<GamePlayManager>.Instance.GetGameScore(MonitorId).UserOption.SlideDesign]
                : GameNoteImageContainer.NormalStar[
                    (int)Singleton<GamePlayManager>.Instance.GetGameScore(MonitorId).UserOption.SlideDesign,
                    (int)Singleton<GamePlayManager>.Instance.GetGameScore(MonitorId).UserOption.StarType];
            EachFlag = note.isEach;

            var segment = note;
            var pathIndex = 0;
            var arrowIndex = 0;
            while (segment != null && pathIndex < _slideVecListList.Count)
            {
                var path = _slideVecListList[pathIndex];
                var arrowCount = path.Count - 2;
                if (pathIndex == _slideVecListList.Count - 1
                    && !(path[path.Count - 2].z + 23.556f < path[path.Count - 1].z))
                {
                    arrowCount--;
                }

                if (arrowCount < 0)
                    arrowCount = 0;

                var pathYellow = note.isEach || ForceYellowRuntime.IsForceYellow(segment);
                var sprite = pathYellow
                    ? GameNoteImageContainer.EachSlide[(int)Singleton<GamePlayManager>.Instance.GetGameScore(MonitorId).UserOption.SlideDesign]
                    : GameNoteImageContainer.NormalSlide[(int)Singleton<GamePlayManager>.Instance.GetGameScore(MonitorId).UserOption.SlideDesign];
                for (var i = 0; i < arrowCount && arrowIndex < _spriteRenders.Count; i++, arrowIndex++)
                    _spriteRenders[arrowIndex].sprite = sprite;

                NoteData next = null;
                for (var childIndex = 0; childIndex < segment.child.Count; childIndex++)
                {
                    var child = segment.child[childIndex];
                    if (child != null && child.type.isConnectSlide())
                    {
                        next = child;
                        break;
                    }
                }

                segment = next;
                pathIndex++;
            }
        }

        public extern void orig_Execute();

        public void Execute()
        {
            orig_Execute();
            if (MineRuntime.IsMine(this))
                MineRuntime.ApplyVisual(this, true);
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
                    var beforeComplete = _hitIndex >= _hitAreaList.Count;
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
                        _hitIndex >= _hitAreaList.Count,
                        MineCompletionSource.Player);
                }

                if (MineRuntime.IsMine(this) && !IsEnd())
                {
                    var playerProgress = _hitIndex;
                    var automaticBeforeComplete = _hitIndex >= _hitAreaList.Count;
                    var automaticScope = MineRuntime.EnterAutomaticNoteCheck(this);
                    try
                    {
                        orig_NoteCheck();
                    }
                    finally
                    {
                        MineRuntime.Exit(automaticScope);
                    }

                    if (!IsEnd() && _hitIndex < playerProgress)
                        _hitIndex = playerProgress;

                    MineRuntime.ObserveRequiredCompletion(
                        this,
                        automaticBeforeComplete,
                        _hitIndex >= _hitAreaList.Count,
                        MineCompletionSource.Automatic);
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

        protected extern void orig_PlayJudgeSe();

        protected void PlayJudgeSe()
        {
            if (MineRuntime.IsMine(this))
                return;

            orig_PlayJudgeSe();
        }

        protected extern void orig_ReserveSlideTouchSe();

        protected void ReserveSlideTouchSe()
        {
            if (MineRuntime.IsMine(this))
                return;

            orig_ReserveSlideTouchSe();
        }

        protected extern void orig_UpdateBreakEffect();

        protected void UpdateBreakEffect()
        {
            if (MineRuntime.IsMine(this))
                return;

            orig_UpdateBreakEffect();
        }

        public extern void orig_SetForcePlayResult(int monitorId, NoteData note, NoteJudge.ETiming timing);

        public void SetForcePlayResult(int monitorId, NoteData note, NoteJudge.ETiming timing)
        {
            var scope = MineRuntime.EnterForcedTimeout(monitorId, note);
            try
            {
                orig_SetForcePlayResult(monitorId, note, timing);
            }
            finally
            {
                MineRuntime.Exit(scope);
            }
        }
    }
}
