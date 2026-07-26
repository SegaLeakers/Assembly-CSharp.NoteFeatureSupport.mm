#pragma warning disable CS0626
using MAI2.Util;
using Manager;
using NoteFeatureSupport;

namespace Monitor
{
    public class patch_HoldNote : HoldNote
    {
        public extern void orig_Initialize(NoteData note);

        public void Initialize(NoteData note)
        {
            MineRuntime.PrepareRuntime(this);
            orig_Initialize(note);
            MineRuntime.BindRuntime(this, note, MonitorId, NoteIndex);
            MineRuntime.ApplyVisual(this, MineRuntime.IsMine(this), ExObj);
            if (ForceYellowRuntime.IsForceYellow(note))
            {
                SetEach(true);
                EachFlag = note.isEach;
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
            try
            {
                if (!MineRuntime.IsMine(this))
                {
                    orig_NoteCheck();
                    return;
                }

                var playerHead = __MineHasPlayerHeadInput();
                var playerBody = __MineHasPlayerBodyInput();
                if (playerHead || playerBody)
                    MineRuntime.MarkPlayerTriggered(this);

                if (playerHead)
                {
                    var playerScope = MineRuntime.EnterPlayerNoteCheck(this);
                    try
                    {
                        orig_NoteCheck();
                    }
                    finally
                    {
                        MineRuntime.Exit(playerScope);
                    }
                }

                if (!MineRuntime.IsMine(this) || IsEnd())
                    return;

                var automaticScope = MineRuntime.EnterAutomaticNoteCheck(this);
                try
                {
                    orig_NoteCheck();
                }
                finally
                {
                    MineRuntime.Exit(automaticScope);
                }
            }
            finally
            {
                if (MineRuntime.IsMine(this))
                    MineRuntime.ApplyVisual(this, true);
            }
        }

        private bool __MineHasPlayerHeadInput()
        {
            if (HeadJudged
                || !IsNoteCheckTimeStart(Singleton<GamePlayManager>.Instance.GetGameScore(MonitorId).UserOption.GetJudgeTimingFrame())
                || !IsJudgeNote()
                || InputManager.IsUsedThisFrame(MonitorId, (InputManager.ButtonSetting)ButtonId))
            {
                return false;
            }

            return InputManager.InGameButtonDown(MonitorId, (InputManager.ButtonSetting)ButtonId)
                || InputManager.InGameTouchPanelAreaDown(MonitorId, (InputManager.ButtonSetting)ButtonId);
        }

        private bool __MineHasPlayerBodyInput()
        {
            if (!HeadJudged
                || !IsNoteCheckTimeHoldHeadIgnoreJudgeWait()
                || !IsNoteCheckTimeHoldTailIgnoreJudgeWait()
                || InputManager.IsUsedThisFrame(MonitorId, (InputManager.ButtonSetting)ButtonId))
            {
                return false;
            }

            return InputManager.GetButtonPush(MonitorId, (InputManager.ButtonSetting)ButtonId)
                || InputManager.GetTouchPanelAreaPush(MonitorId, (InputManager.ButtonSetting)ButtonId);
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
                        JudgeGradeObject.Initialize(NoteJudge.ETiming.TooLate, JudgeTimingDiffMsec, NoteJudge.EJudgeType.HoldOut);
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

        protected extern void orig_PlayJudgeHeadSe();

        protected void PlayJudgeHeadSe()
        {
            if (MineRuntime.IsMine(this))
                return;

            orig_PlayJudgeHeadSe();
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
