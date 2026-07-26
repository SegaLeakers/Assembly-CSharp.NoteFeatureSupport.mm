#pragma warning disable CS0626
using Manager;
using NoteFeatureSupport;

namespace Monitor
{
    public abstract class patch_NoteBase : NoteBase
    {
        public new int MonitorId
        {
            get => MonitorIndex;
            set
            {
                MonitorIndex = value;
                MineRuntime.PrepareRuntime(this);
            }
        }

        public extern void orig_SetJudgeObject(JudgeGrade judgeGrade, TouchEffect judgeEffect);

        public void SetJudgeObject(JudgeGrade judgeGrade, TouchEffect judgeEffect)
        {
            orig_SetJudgeObject(judgeGrade, judgeEffect);
            MineRuntime.BindRuntimeFromIndex(this, MonitorId, NoteIndex);
            MineRuntime.ApplyVisual(this, MineRuntime.IsMine(this), ExObj);
            var note = ForceYellowRuntime.FindNote(MonitorId, NoteIndex);
            if (ForceYellowRuntime.IsForceYellow(note))
            {
                SetEach(true);
                EachFlag = note.isEach;
            }
        }

        public extern void orig_Initialize(NoteData note);

        public void Initialize(NoteData note)
        {
            MineRuntime.PrepareRuntime(this);
            orig_Initialize(note);
            MineRuntime.BindRuntime(this, note, MonitorId, NoteIndex);
        }

        protected extern void orig_NoteCheck();

        protected void NoteCheck()
        {
            __MineNoteCheck();
        }

        protected void __MineNoteCheck()
        {
            if (!MineRuntime.IsMine(this))
            {
                orig_NoteCheck();
                return;
            }

            if (!MineRuntime.HasCompletionSource(this))
            {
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

                MineRuntime.ObserveCompletion(this, before, GetJudgeResult(), MineCompletionSource.Player);
            }

            if (!MineRuntime.IsMine(this) || IsEnd())
                return;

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

        protected extern void orig_EndNote();

        protected void EndNote()
        {
            __MineEndNote();
        }

        protected void __MineEndNote()
        {
            var scope = MineRuntime.EnterFeedback(this);
            try
            {
                orig_EndNote();
            }
            finally
            {
                MineRuntime.Exit(scope);
            }

            try
            {
                if (MineRuntime.TryBeginLiveMiss(this))
                {
                    var feedbackScope = MineRuntime.EnterVisibleMineFeedback();
                    try
                    {
                        JudgeGradeObject.Initialize(NoteJudge.ETiming.TooLate, JudgeTimingDiffMsec, JudgeType);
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

        protected extern void orig_PlayJudgeSe();

        protected void PlayJudgeSe()
        {
            if (MineRuntime.IsMine(this))
                return;

            orig_PlayJudgeSe();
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
