using System;
using System.Text;

namespace NoteFeatureSupport
{
    internal readonly struct NoteModifierTailParseResult
    {
        internal NoteModifierTailParseResult(
            bool isMine,
            bool isForceYellow,
            bool isForceYellowMovingStar,
            string sanitizedTail)
        {
            IsMine = isMine;
            IsForceYellow = isForceYellow;
            IsForceYellowMovingStar = isForceYellowMovingStar;
            SanitizedTail = sanitizedTail ?? string.Empty;
        }

        internal bool IsMine { get; }

        internal bool IsForceYellow { get; }

        internal bool IsForceYellowMovingStar { get; }

        internal bool HasPrivateModifier => IsMine || IsForceYellow || IsForceYellowMovingStar;

        internal string SanitizedTail { get; }
    }

    internal static class NoteModifierTailParser
    {
        private const string MineMarker = "!m";
        private const string ForceYellowMarker = "!y";
        private const string ForceYellowMovingStarMarker = "!yh";

        internal static bool TryParse(string tail, out NoteModifierTailParseResult result, out string reason)
        {
            result = new NoteModifierTailParseResult(false, false, false, tail);
            reason = string.Empty;

            if (tail == null)
            {
                reason = "modifier tail is null";
                return false;
            }

            if (tail.IndexOf('!') < 0)
                return true;

            var isMine = false;
            var isForceYellow = false;
            var isForceYellowMovingStar = false;
            var sanitized = new StringBuilder(tail.Length);

            for (var index = 0; index < tail.Length;)
            {
                if (tail[index] != '!')
                {
                    sanitized.Append(tail[index]);
                    index++;
                    continue;
                }

                if (MatchesMarker(tail, index, ForceYellowMovingStarMarker))
                {
                    if (isForceYellowMovingStar)
                    {
                        reason = "duplicate !yh modifier";
                        return false;
                    }

                    isForceYellowMovingStar = true;
                    index += ForceYellowMovingStarMarker.Length;
                    continue;
                }

                if (MatchesMarker(tail, index, ForceYellowMarker))
                {
                    if (isForceYellow)
                    {
                        reason = "duplicate !y modifier";
                        return false;
                    }

                    isForceYellow = true;
                    index += ForceYellowMarker.Length;
                    continue;
                }

                if (MatchesMarker(tail, index, MineMarker))
                {
                    if (isMine)
                    {
                        reason = "duplicate !m modifier";
                        return false;
                    }

                    isMine = true;
                    index += MineMarker.Length;
                    continue;
                }

                reason = "unknown or malformed private modifier at offset " + index;
                return false;
            }

            if (isMine && (isForceYellow || isForceYellowMovingStar))
            {
                reason = "Force Yellow cannot coexist with Mine";
                return false;
            }

            result = new NoteModifierTailParseResult(
                isMine,
                isForceYellow,
                isForceYellowMovingStar,
                sanitized.ToString());
            return true;
        }

        private static bool MatchesMarker(string value, int index, string marker)
        {
            if (index + marker.Length > value.Length)
                return false;
            return string.CompareOrdinal(value, index, marker, 0, marker.Length) == 0;
        }

        internal static int CountMarker(string value, string marker)
        {
            if (string.IsNullOrEmpty(value) || string.IsNullOrEmpty(marker))
                return 0;

            var count = 0;
            var startIndex = 0;
            while (startIndex <= value.Length - marker.Length)
            {
                var markerIndex = value.IndexOf(marker, startIndex, StringComparison.Ordinal);
                if (markerIndex < 0)
                    break;

                count++;
                startIndex = markerIndex + marker.Length;
            }

            return count;
        }
    }

    // 保留旧内部类型，避免图表生成工具与既有测试工程必须同步改名。
    internal readonly struct MineTailParseResult
    {
        internal MineTailParseResult(bool isMine, string sanitizedTail)
        {
            IsMine = isMine;
            SanitizedTail = sanitizedTail ?? string.Empty;
        }

        internal bool IsMine { get; }

        internal string SanitizedTail { get; }
    }

    internal static class MineTailParser
    {
        private const string MineMarker = "!m";

        internal static bool TryParse(string tail, out MineTailParseResult result, out string reason)
        {
            NoteModifierTailParseResult parsed;
            var success = NoteModifierTailParser.TryParse(tail, out parsed, out reason);
            result = new MineTailParseResult(success && parsed.IsMine, success ? parsed.SanitizedTail : tail);
            return success;
        }

        internal static int CountMineMarkers(string value)
        {
            if (string.IsNullOrEmpty(value))
                return 0;

            return NoteModifierTailParser.CountMarker(value, MineMarker);
        }
    }
}
