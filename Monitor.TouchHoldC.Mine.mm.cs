#pragma warning disable CS0626
using MAI2.Util;
using Manager;
using NoteFeatureSupport;

namespace Monitor
{
    public class patch_TouchHoldC : TouchHoldC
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

        private bool __MineHasPlayerHeadInput()
        {
            return !HeadJudged
                && IsNoteCheckTimeStart(Singleton<GamePlayManager>.Instance.GetGameScore(MonitorId).UserOption.GetJudgeTimingFrame())
                && IsJudgeNote()
                && !__MineIsUsedThisFrameArea()
                && __MineIsHoldTriggerDown();
        }

        private bool __MineHasPlayerBodyInput()
        {
            return HeadJudged
                && IsNoteCheckTimeHoldHeadIgnoreJudgeWait()
                && IsNoteCheckTimeHoldTailIgnoreJudgeWait()
                && !__MineIsUsedThisFrameArea()
                && __MineIsHoldTriggerPush();
        }

        private bool __MineIsHoldTriggerDown()
        {
            if (TouchArea == TouchSensorType.B)
                return InputManager.InGameTouchPanelArea_B_Down(MonitorId, (InputManager.ButtonSetting)ButtonId);
            if (TouchArea == TouchSensorType.E)
                return InputManager.InGameTouchPanelArea_E_Down(MonitorId, (InputManager.ButtonSetting)ButtonId);
            if (TouchArea == TouchSensorType.A)
                return InputManager.InGameTouchPanelAreaDown(MonitorId, (InputManager.ButtonSetting)ButtonId);
            if (TouchArea == TouchSensorType.D)
                return InputManager.InGameTouchPanelArea_D_Down(MonitorId, (InputManager.ButtonSetting)ButtonId);
            if (TouchArea == TouchSensorType.C)
                return InputManager.InGameTouchPanelArea_C_Down(MonitorId);

            return false;
        }

        private bool __MineIsHoldTriggerPush()
        {
            if (TouchArea == TouchSensorType.B)
                return InputManager.InGameTouchPanelArea_B_Push(MonitorId, (InputManager.ButtonSetting)ButtonId);
            if (TouchArea == TouchSensorType.E)
                return InputManager.InGameTouchPanelArea_E_Push(MonitorId, (InputManager.ButtonSetting)ButtonId);
            if (TouchArea == TouchSensorType.A)
                return InputManager.InGameTouchPanelAreaPush(MonitorId, (InputManager.ButtonSetting)ButtonId);
            if (TouchArea == TouchSensorType.D)
                return InputManager.InGameTouchPanelArea_D_Push(MonitorId, (InputManager.ButtonSetting)ButtonId);
            if (TouchArea == TouchSensorType.C)
                return InputManager.InGameTouchPanelArea_C_Push(MonitorId);

            return false;
        }

        private bool __MineIsUsedThisFrameArea()
        {
            if (TouchArea == TouchSensorType.B)
                return InputManager.IsUsedThisFrame(MonitorId, (InputManager.TouchPanelArea)(ButtonId + 8));
            if (TouchArea == TouchSensorType.E)
                return InputManager.IsUsedThisFrame(MonitorId, (InputManager.TouchPanelArea)(ButtonId + 26));
            if (TouchArea == TouchSensorType.A)
                return InputManager.IsUsedThisFrame(MonitorId, (InputManager.TouchPanelArea)ButtonId);
            if (TouchArea == TouchSensorType.D)
                return InputManager.IsUsedThisFrame(MonitorId, (InputManager.TouchPanelArea)(ButtonId + 18));
            if (TouchArea == TouchSensorType.C)
                return InputManager.IsUsedThisFrame(MonitorId, (InputManager.TouchPanelArea)(ButtonId + 16));

            return false;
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

        protected extern void orig_PlayJudgeHeadSe();

        protected void PlayJudgeHeadSe()
        {
            if (MineRuntime.IsMine(this))
                return;

            orig_PlayJudgeHeadSe();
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
