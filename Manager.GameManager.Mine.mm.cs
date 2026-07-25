#pragma warning disable CS0626
using NoteFeatureSupport;

namespace Manager
{
    public static class patch_GameManager
    {
        public static extern bool orig_IsAutoPlay();

        public static bool IsAutoPlay()
        {
            if (MineRuntime.ForceMineManualPlay)
                return false;
            if (MineRuntime.ForceMineAutoPlay)
                return true;

            return orig_IsAutoPlay();
        }

        public static extern NoteJudge.ETiming orig_AutoJudge();

        public static NoteJudge.ETiming AutoJudge()
        {
            // Mine 自带的自动判定不是全局 AutoPlay，不调用原方法，避免写入 SpecialAP。
            if (MineRuntime.ForceMineAutoPlay)
                return NoteJudge.ETiming.Critical;

            return orig_AutoJudge();
        }

        public static extern long orig_GetGameMSecAdd();

        public static long GetGameMSecAdd()
        {
            return MineRuntime.SuppressFrameAdvance ? 0L : orig_GetGameMSecAdd();
        }

        public static extern double orig_GetGameMSecAddD();

        public static double GetGameMSecAddD()
        {
            return MineRuntime.SuppressFrameAdvance ? 0.0 : orig_GetGameMSecAddD();
        }
    }
}
