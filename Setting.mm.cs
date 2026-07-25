// NoteFeatureSupport.Setting — 从 mai2.ini 读取物件池容量配置。
using MAI2System;

namespace NoteFeatureSupport
{
    public static class Setting
    {
        private const string SectionName = "Patches";

        private static bool init;

        public static int TapObjectPoolCapacity { get; set; } = 64;
        public static int HoldObjectPoolCapacity { get; set; } = 64;
        public static int BreakHoldObjectPoolCapacity { get; set; } = 64;
        public static int StarObjectPoolCapacity { get; set; } = 64;
        public static int BreakStarObjectPoolCapacity { get; set; } = 64;
        public static int BreakObjectPoolCapacity { get; set; } = 64;
        public static int TouchBObjectPoolCapacity { get; set; } = 64;
        public static int TouchCTapObjectPoolCapacity { get; set; } = 8;
        public static int TouchBHoldObjectPoolCapacity { get; set; } = 64;
        public static int TouchCHoldObjectPoolCapacity { get; set; } = 8;
        public static int SlideObjectPoolCapacity { get; set; } = 24;
        public static int FanSlideObjectPoolCapacity { get; set; } = 4;
        public static int SlideJudgeObjectPoolCapacity { get; set; } = 16;
        public static int ArrowObjectPoolCapacity { get; set; } = 640;
        public static int BreakArrowObjectPoolCapacity { get; set; } = 640;
        public static int GuideObjectPoolCapacity { get; set; } = 128;
        public static int BarGuideObjectPoolCapacity { get; set; } = 12;

        static Setting()
        {
            if (init)
                return;
            init = true;

            using (var iniFile = new IniFile("mai2.ini"))
            {
                TapObjectPoolCapacity = ReadCapacity(iniFile, nameof(TapObjectPoolCapacity), 64);
                HoldObjectPoolCapacity = ReadCapacity(iniFile, nameof(HoldObjectPoolCapacity), 64);
                BreakHoldObjectPoolCapacity = ReadCapacity(iniFile, nameof(BreakHoldObjectPoolCapacity), 64);
                StarObjectPoolCapacity = ReadCapacity(iniFile, nameof(StarObjectPoolCapacity), 64);
                BreakStarObjectPoolCapacity = ReadCapacity(iniFile, nameof(BreakStarObjectPoolCapacity), 64);
                BreakObjectPoolCapacity = ReadCapacity(iniFile, nameof(BreakObjectPoolCapacity), 64);
                TouchBObjectPoolCapacity = ReadCapacity(iniFile, nameof(TouchBObjectPoolCapacity), 64);
                TouchCTapObjectPoolCapacity = ReadCapacity(iniFile, nameof(TouchCTapObjectPoolCapacity), 8);
                TouchBHoldObjectPoolCapacity = ReadCapacity(iniFile, nameof(TouchBHoldObjectPoolCapacity), 64);
                TouchCHoldObjectPoolCapacity = ReadCapacity(iniFile, nameof(TouchCHoldObjectPoolCapacity), 8);
                SlideObjectPoolCapacity = ReadCapacity(iniFile, nameof(SlideObjectPoolCapacity), 24);
                FanSlideObjectPoolCapacity = ReadCapacity(iniFile, nameof(FanSlideObjectPoolCapacity), 4);
                SlideJudgeObjectPoolCapacity = ReadCapacity(iniFile, nameof(SlideJudgeObjectPoolCapacity), 16);
                ArrowObjectPoolCapacity = ReadCapacity(iniFile, nameof(ArrowObjectPoolCapacity), 640);
                BreakArrowObjectPoolCapacity = ReadCapacity(iniFile, nameof(BreakArrowObjectPoolCapacity), 640);
                GuideObjectPoolCapacity = ReadCapacity(iniFile, nameof(GuideObjectPoolCapacity), 128);
                BarGuideObjectPoolCapacity = ReadCapacity(iniFile, nameof(BarGuideObjectPoolCapacity), 12);
            }

            PatchLog.WriteLine("---------NoteFeatureSupport.Setting----------");
            PatchLog.WriteLine($"TapObjectPoolCapacity = {TapObjectPoolCapacity}");
            PatchLog.WriteLine($"HoldObjectPoolCapacity = {HoldObjectPoolCapacity}");
            PatchLog.WriteLine($"BreakHoldObjectPoolCapacity = {BreakHoldObjectPoolCapacity}");
            PatchLog.WriteLine($"StarObjectPoolCapacity = {StarObjectPoolCapacity}");
            PatchLog.WriteLine($"BreakStarObjectPoolCapacity = {BreakStarObjectPoolCapacity}");
            PatchLog.WriteLine($"BreakObjectPoolCapacity = {BreakObjectPoolCapacity}");
            PatchLog.WriteLine($"TouchBObjectPoolCapacity = {TouchBObjectPoolCapacity}");
            PatchLog.WriteLine($"TouchCTapObjectPoolCapacity = {TouchCTapObjectPoolCapacity}");
            PatchLog.WriteLine($"TouchBHoldObjectPoolCapacity = {TouchBHoldObjectPoolCapacity}");
            PatchLog.WriteLine($"TouchCHoldObjectPoolCapacity = {TouchCHoldObjectPoolCapacity}");
            PatchLog.WriteLine($"SlideObjectPoolCapacity = {SlideObjectPoolCapacity}");
            PatchLog.WriteLine($"FanSlideObjectPoolCapacity = {FanSlideObjectPoolCapacity}");
            PatchLog.WriteLine($"SlideJudgeObjectPoolCapacity = {SlideJudgeObjectPoolCapacity}");
            PatchLog.WriteLine($"ArrowObjectPoolCapacity = {ArrowObjectPoolCapacity}");
            PatchLog.WriteLine($"BreakArrowObjectPoolCapacity = {BreakArrowObjectPoolCapacity}");
            PatchLog.WriteLine($"GuideObjectPoolCapacity = {GuideObjectPoolCapacity}");
            PatchLog.WriteLine($"BarGuideObjectPoolCapacity = {BarGuideObjectPoolCapacity}");
            PatchLog.WriteLine("--------------------------------------");
        }

        private static int ReadCapacity(IniFile iniFile, string key, int originalCapacity)
        {
            var configuredCapacity = iniFile.getValue(SectionName, key, originalCapacity);
            if (configuredCapacity >= originalCapacity)
                return configuredCapacity;

            PatchLog.WriteLine(
                $"[Pool] {key}={configuredCapacity} is below the original capacity {originalCapacity}; using {originalCapacity}.");
            return originalCapacity;
        }
    }
}
