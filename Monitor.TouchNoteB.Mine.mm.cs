#pragma warning disable CS0626
using Manager;
using NoteFeatureSupport;

namespace Monitor
{
    public class patch_TouchNoteB : TouchNoteB
    {
        public extern void orig_Initialize(NoteData note);

        public void Initialize(NoteData note)
        {
            var isConcreteNote = GetType() == typeof(TouchNoteB);
            if (isConcreteNote)
                MineRuntime.PrepareRuntime(this);

            orig_Initialize(note);

            if (isConcreteNote)
            {
                MineRuntime.BindRuntime(this, note, MonitorId, NoteIndex);
                MineRuntime.ApplyVisual(this, MineRuntime.IsMine(this), ExObj);
                if (ForceYellowRuntime.IsForceYellow(note))
                {
                    SetEach(true);
                    EachFlag = note.isEach;
                }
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
                        JudgeGradeObject.Initialize(NoteJudge.ETiming.TooLate, JudgeTimingDiffMsec, NoteJudge.EJudgeType.Touch);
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

        protected extern void orig_ReserveTouchHoldLoopSe(NoteJudge.JudgeBox judge, bool loopDisable);

        protected void ReserveTouchHoldLoopSe(NoteJudge.JudgeBox judge, bool loopDisable)
        {
            if (MineRuntime.IsMine(this))
                return;

            orig_ReserveTouchHoldLoopSe(judge, loopDisable);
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
