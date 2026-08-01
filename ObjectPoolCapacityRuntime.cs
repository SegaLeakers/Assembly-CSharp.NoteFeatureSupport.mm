// 按玩家保存谱面级物件池容量，并与 mai2.ini 的全局值合并。
using System;
using System.Collections.Generic;
using System.IO;
using MAI2.Util;
using Manager;

namespace NoteFeatureSupport
{
    internal sealed class ResolvedObjectPoolCapacities
    {
        internal int Tap;
        internal int Hold;
        internal int BreakHold;
        internal int Star;
        internal int BreakStar;
        internal int Break;
        internal int TouchB;
        internal int TouchCTap;
        internal int TouchBHold;
        internal int TouchCHold;
        internal int Slide;
        internal int FanSlide;
        internal int SlideJudge;
        internal int Arrow;
        internal int BreakArrow;
        internal int Guide;
        internal int BarGuide;
    }

    internal static class ObjectPoolCapacityRuntime
    {
        private static readonly object Sync = new object();

        private static readonly Dictionary<int, ObjectPoolCapacityCommandSet> CommandsByMonitor =
            new Dictionary<int, ObjectPoolCapacityCommandSet>();

        internal static void ClearAll()
        {
            lock (Sync)
                CommandsByMonitor.Clear();
        }

        internal static void ClearMonitor(int monitorIndex)
        {
            lock (Sync)
                CommandsByMonitor.Remove(monitorIndex);
        }

        internal static void LoadChart(int monitorIndex, string chartPath)
        {
            ObjectPoolCapacityParseResult result;
            try
            {
                if (!string.IsNullOrEmpty(chartPath)
                    && LCPackage.Manager.FileExist(chartPath, SearchOption.TopDirectoryOnly))
                {
                    using (var reader = LCPackage.Manager.OpenText(chartPath))
                        result = ObjectPoolCapacityCommandParser.Parse(reader);
                }
                else
                {
                    string chartText;
                    if (!string.IsNullOrEmpty(chartPath)
                        && Singleton<DLMusicScoreManager>.Instance.ExistsMusicScore(
                            chartPath,
                            monitorIndex,
                            out chartText)
                        && !string.IsNullOrEmpty(chartText))
                    {
                        result = ObjectPoolCapacityCommandParser.Parse(chartText);
                    }
                    else
                    {
                        result = ObjectPoolCapacityCommandParser.Parse(string.Empty);
                    }
                }
            }
            catch (Exception exception)
            {
                result = ObjectPoolCapacityCommandParser.Parse(string.Empty);
                PatchLog.Error(
                    $"[Pool] failed to read MA2 capacity commands: monitor={monitorIndex}, path={chartPath}, " +
                    $"reason={exception.GetType().Name}: {exception.Message}");
            }

            lock (Sync)
                CommandsByMonitor[monitorIndex] = result.Commands;

            for (var i = 0; i < result.Issues.Count; i++)
            {
                var issue = result.Issues[i];
                var message =
                    $"[Pool] MA2 capacity command: monitor={monitorIndex}, path={chartPath}, line={issue.LineNumber}, " +
                    $"key={issue.Key}, raw={issue.RawLine}, reason={issue.Reason}";
                if (issue.IsError)
                    PatchLog.Error(message);
                else
                    PatchLog.WriteLine(message);
            }

            PatchLog.WriteLine(
                $"[Pool] loaded MA2 capacity commands: monitor={monitorIndex}, path={chartPath}, count={result.Commands.Count}");
        }

        internal static ResolvedObjectPoolCapacities Resolve(int monitorIndex)
        {
            return new ResolvedObjectPoolCapacities
            {
                Tap = Resolve(monitorIndex, ObjectPoolCapacityKeys.Tap, Setting.TapObjectPoolCapacity),
                Hold = Resolve(monitorIndex, ObjectPoolCapacityKeys.Hold, Setting.HoldObjectPoolCapacity),
                BreakHold = Resolve(monitorIndex, ObjectPoolCapacityKeys.BreakHold, Setting.BreakHoldObjectPoolCapacity),
                Star = Resolve(monitorIndex, ObjectPoolCapacityKeys.Star, Setting.StarObjectPoolCapacity),
                BreakStar = Resolve(monitorIndex, ObjectPoolCapacityKeys.BreakStar, Setting.BreakStarObjectPoolCapacity),
                Break = Resolve(monitorIndex, ObjectPoolCapacityKeys.Break, Setting.BreakObjectPoolCapacity),
                TouchB = Resolve(monitorIndex, ObjectPoolCapacityKeys.TouchB, Setting.TouchBObjectPoolCapacity),
                TouchCTap = Resolve(monitorIndex, ObjectPoolCapacityKeys.TouchCTap, Setting.TouchCTapObjectPoolCapacity),
                TouchBHold = Resolve(monitorIndex, ObjectPoolCapacityKeys.TouchBHold, Setting.TouchBHoldObjectPoolCapacity),
                TouchCHold = Resolve(monitorIndex, ObjectPoolCapacityKeys.TouchCHold, Setting.TouchCHoldObjectPoolCapacity),
                Slide = Resolve(monitorIndex, ObjectPoolCapacityKeys.Slide, Setting.SlideObjectPoolCapacity),
                FanSlide = Resolve(monitorIndex, ObjectPoolCapacityKeys.FanSlide, Setting.FanSlideObjectPoolCapacity),
                SlideJudge = Resolve(monitorIndex, ObjectPoolCapacityKeys.SlideJudge, Setting.SlideJudgeObjectPoolCapacity),
                Arrow = Resolve(monitorIndex, ObjectPoolCapacityKeys.Arrow, Setting.ArrowObjectPoolCapacity),
                BreakArrow = Resolve(monitorIndex, ObjectPoolCapacityKeys.BreakArrow, Setting.BreakArrowObjectPoolCapacity),
                Guide = Resolve(monitorIndex, ObjectPoolCapacityKeys.Guide, Setting.GuideObjectPoolCapacity),
                BarGuide = Resolve(monitorIndex, ObjectPoolCapacityKeys.BarGuide, Setting.BarGuideObjectPoolCapacity)
            };
        }

        private static int Resolve(int monitorIndex, string key, int fallback)
        {
            lock (Sync)
            {
                ObjectPoolCapacityCommandSet commands;
                int value;
                if (CommandsByMonitor.TryGetValue(monitorIndex, out commands)
                    && commands.TryGetValue(key, out value))
                {
                    return value;
                }
            }

            return fallback;
        }
    }
}
