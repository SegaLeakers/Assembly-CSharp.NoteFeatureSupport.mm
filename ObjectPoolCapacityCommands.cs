// MA2 物件池容量指令的纯文本解析器；不依赖游戏运行时，便于离线测试。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace NoteFeatureSupport
{
    internal static class ObjectPoolCapacityKeys
    {
        internal const string Tap = "TapObjectPoolCapacity";
        internal const string Hold = "HoldObjectPoolCapacity";
        internal const string BreakHold = "BreakHoldObjectPoolCapacity";
        internal const string Star = "StarObjectPoolCapacity";
        internal const string BreakStar = "BreakStarObjectPoolCapacity";
        internal const string Break = "BreakObjectPoolCapacity";
        internal const string TouchB = "TouchBObjectPoolCapacity";
        internal const string TouchCTap = "TouchCTapObjectPoolCapacity";
        internal const string TouchBHold = "TouchBHoldObjectPoolCapacity";
        internal const string TouchCHold = "TouchCHoldObjectPoolCapacity";
        internal const string Slide = "SlideObjectPoolCapacity";
        internal const string FanSlide = "FanSlideObjectPoolCapacity";
        internal const string SlideJudge = "SlideJudgeObjectPoolCapacity";
        internal const string Arrow = "ArrowObjectPoolCapacity";
        internal const string BreakArrow = "BreakArrowObjectPoolCapacity";
        internal const string Guide = "GuideObjectPoolCapacity";
        internal const string BarGuide = "BarGuideObjectPoolCapacity";

        internal static bool TryGetOriginalCapacity(string key, out int capacity)
        {
            switch (key)
            {
                case Tap:
                case Hold:
                case BreakHold:
                case Star:
                case BreakStar:
                case Break:
                case TouchB:
                case TouchBHold:
                    capacity = 64;
                    return true;
                case TouchCTap:
                case TouchCHold:
                    capacity = 8;
                    return true;
                case Slide:
                    capacity = 24;
                    return true;
                case FanSlide:
                    capacity = 4;
                    return true;
                case SlideJudge:
                    capacity = 16;
                    return true;
                case Arrow:
                case BreakArrow:
                    capacity = 640;
                    return true;
                case Guide:
                    capacity = 128;
                    return true;
                case BarGuide:
                    capacity = 12;
                    return true;
                default:
                    capacity = 0;
                    return false;
            }
        }
    }

    internal sealed class ObjectPoolCapacityCommandSet
    {
        private readonly Dictionary<string, int> values =
            new Dictionary<string, int>(StringComparer.Ordinal);

        internal int Count => values.Count;

        internal bool TryGetValue(string key, out int value)
        {
            return values.TryGetValue(key, out value);
        }

        internal void Set(string key, int value)
        {
            values[key] = value;
        }
    }

    internal sealed class ObjectPoolCapacityCommandIssue
    {
        internal int LineNumber;
        internal string Key;
        internal string RawLine;
        internal string Reason;
        internal bool IsError;
    }

    internal sealed class ObjectPoolCapacityParseResult
    {
        internal ObjectPoolCapacityCommandSet Commands { get; } = new ObjectPoolCapacityCommandSet();

        internal List<ObjectPoolCapacityCommandIssue> Issues { get; } =
            new List<ObjectPoolCapacityCommandIssue>();
    }

    internal static class ObjectPoolCapacityCommandParser
    {
        internal static ObjectPoolCapacityParseResult Parse(string text)
        {
            using (var reader = new StringReader(text ?? string.Empty))
                return Parse(reader);
        }

        internal static ObjectPoolCapacityParseResult Parse(TextReader reader)
        {
            var result = new ObjectPoolCapacityParseResult();
            if (reader == null)
                return result;

            string line;
            var lineNumber = 0;
            while ((line = reader.ReadLine()) != null)
            {
                lineNumber++;
                ParseLine(line, lineNumber, result);
            }

            return result;
        }

        private static void ParseLine(string rawLine, int lineNumber, ObjectPoolCapacityParseResult result)
        {
            var line = (rawLine ?? string.Empty).TrimEnd('\r');
            if (line.Length != 0 && line[0] == '\uFEFF')
                line = line.Substring(1);
            if (line.Length == 0)
                return;

            var tabIndex = line.IndexOf('\t');
            var spaceIndex = line.IndexOf(' ');
            var keyEnd = FirstSeparatorIndex(tabIndex, spaceIndex, line.Length);
            var key = line.Substring(0, keyEnd);

            int originalCapacity;
            if (!ObjectPoolCapacityKeys.TryGetOriginalCapacity(key, out originalCapacity))
                return;

            if (tabIndex < 0)
            {
                AddIssue(
                    result,
                    lineNumber,
                    key,
                    rawLine,
                    spaceIndex >= 0
                        ? "command key and value must be separated by one tab"
                        : "capacity value is missing",
                    true);
                return;
            }

            if (tabIndex != keyEnd)
            {
                AddIssue(result, lineNumber, key, rawLine, "command key and value must be separated by one tab", true);
                return;
            }

            if (line.IndexOf('\t', tabIndex + 1) >= 0)
            {
                AddIssue(result, lineNumber, key, rawLine, "command must contain exactly two tab-separated fields", true);
                return;
            }

            var valueText = line.Substring(tabIndex + 1);
            int capacity;
            if (!int.TryParse(valueText, NumberStyles.Integer, CultureInfo.InvariantCulture, out capacity))
            {
                AddIssue(result, lineNumber, key, rawLine, "capacity must be a valid 32-bit integer", true);
                return;
            }

            if (capacity < originalCapacity)
            {
                AddIssue(
                    result,
                    lineNumber,
                    key,
                    rawLine,
                    $"capacity {capacity} is below the original capacity {originalCapacity}; using {originalCapacity}",
                    false);
                capacity = originalCapacity;
            }

            int previousCapacity;
            if (result.Commands.TryGetValue(key, out previousCapacity))
            {
                AddIssue(
                    result,
                    lineNumber,
                    key,
                    rawLine,
                    $"duplicate command overrides the previous value {previousCapacity}",
                    false);
            }

            result.Commands.Set(key, capacity);
        }

        private static int FirstSeparatorIndex(int tabIndex, int spaceIndex, int fallback)
        {
            if (tabIndex < 0)
                return spaceIndex < 0 ? fallback : spaceIndex;
            if (spaceIndex < 0)
                return tabIndex;
            return Math.Min(tabIndex, spaceIndex);
        }

        private static void AddIssue(
            ObjectPoolCapacityParseResult result,
            int lineNumber,
            string key,
            string rawLine,
            string reason,
            bool isError)
        {
            result.Issues.Add(new ObjectPoolCapacityCommandIssue
            {
                LineNumber = lineNumber,
                Key = key ?? string.Empty,
                RawLine = rawLine ?? string.Empty,
                Reason = reason ?? string.Empty,
                IsError = isError
            });
        }
    }
}
