using System;
using System.Globalization;
using Manager;

namespace NoteFeatureSupport
{
    internal static class ShlCommand
    {
        internal const int SlideTypeValue = 14;

        internal const int ShlRecordValue = 143;
        internal const int NormalShlRecordValue = 144;
        internal const int BreakShlRecordValue = 145;
        internal const int ExShlRecordValue = 146;
        internal const int ExBreakShlRecordValue = 147;
        internal const int ConnectShlRecordValue = 148;
        internal const int RecordEndValue = 149;

        internal static bool IsRecord(Ma2fileRecordID.Def record)
        {
            var value = (int)record;
            return value >= ShlRecordValue && value <= ConnectShlRecordValue;
        }

        internal static bool IsSlideType(SlideType slideType)
        {
            return (int)slideType == SlideTypeValue;
        }

        internal static string GetRecordName(Ma2fileRecordID.Def record)
        {
            switch ((int)record)
            {
            case ShlRecordValue:
                return "SHL";
            case NormalShlRecordValue:
                return "NMSHL";
            case BreakShlRecordValue:
                return "BRSHL";
            case ExShlRecordValue:
                return "EXSHL";
            case ExBreakShlRecordValue:
                return "BXSHL";
            case ConnectShlRecordValue:
                return "CNSHL";
            default:
                return ((int)record).ToString(CultureInfo.InvariantCulture);
            }
        }

        internal static bool TryValidatePositions(
            string startText,
            string endText,
            out int start,
            out int end,
            out string reason)
        {
            start = 0;
            end = 0;
            reason = string.Empty;

            if (!int.TryParse(startText, NumberStyles.Integer, CultureInfo.InvariantCulture, out start)
                || !int.TryParse(endText, NumberStyles.Integer, CultureInfo.InvariantCulture, out end))
            {
                reason = "start and end positions must be integers";
                return false;
            }

            if (start != end)
            {
                reason = $"SHL requires start == end, actual start={start}, end={end}";
                return false;
            }

            return true;
        }
    }
}
