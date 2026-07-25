#pragma warning disable CS0626
using Manager;
using NoteFeatureSupport;

namespace Monitor
{
    public class patch_BreakNote : BreakNote
    {
        public extern void orig_Initialize(NoteData note);

        public void Initialize(NoteData note)
        {
            var isConcreteNote = GetType() == typeof(BreakNote);
            if (isConcreteNote)
                MineRuntime.PrepareRuntime(this);

            orig_Initialize(note);

            if (isConcreteNote)
            {
                MineRuntime.BindRuntime(this, note, MonitorId, NoteIndex);
                MineRuntime.ApplyVisual(this, MineRuntime.IsMine(this), ExObj);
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

        protected extern float orig_GetNoteYPosition();

        protected float GetNoteYPosition()
        {
            var y = orig_GetNoteYPosition();
            if (MineRuntime.IsMine(this) && EffectSprite != null)
            {
                var color = EffectSprite.color;
                color.a = 0f;
                EffectSprite.color = color;
            }

            return y;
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
                        JudgeGradeObject.InitializeBreak(NoteJudge.ETiming.TooLate, JudgeTimingDiffMsec, JudgeType);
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
