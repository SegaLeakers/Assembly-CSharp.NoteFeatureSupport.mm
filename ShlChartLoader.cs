using Manager;

namespace NoteFeatureSupport
{
    internal sealed class ShlChartError
    {
        internal string ChartPath;
        internal int RecordOrdinal;
        internal string RecordType;
        internal string Reason;

        public override string ToString()
        {
            return $"[SHL] chart rejected: path={ChartPath}, record={RecordOrdinal}, type={RecordType}, reason={Reason}";
        }
    }

    internal static class ShlChartLoader
    {
        internal static bool TryValidate(string chartPath, MA2RecordList records, out ShlChartError error)
        {
            error = null;
            if (records == null)
                return true;

            var hasShl = false;
            for (var recordIndex = 0; recordIndex < records.Count; recordIndex++)
            {
                var record = records[recordIndex];
                if (ReferenceEquals(record, null) || !ShlCommand.IsRecord(record.getType()))
                    continue;

                hasShl = true;
                var startText = GetField(record, 3);
                var endText = GetField(record, 6);
                int start;
                int end;
                string reason;
                if (!ShlCommand.TryValidatePositions(startText, endText, out start, out end, out reason))
                {
                    error = CreateError(chartPath, recordIndex, record.getType(), reason);
                    return false;
                }
            }

            if (!hasShl)
                return true;

            string resourceError;
            if (!ShlEmbeddedResource.EnsureAvailable(out resourceError))
            {
                error = CreateResourceError(chartPath, resourceError);
                return false;
            }

            string registrationError;
            if (!ShlSlideManagerSupport.EnsureReady(out registrationError))
            {
                error = CreateResourceError(chartPath, registrationError);
                return false;
            }

            return true;
        }

        private static string GetField(MA2Record record, int index)
        {
            if (record._str == null || index < 0 || index >= record._str.Count)
                return string.Empty;
            return record._str[index] ?? string.Empty;
        }

        private static ShlChartError CreateError(
            string chartPath,
            int zeroBasedRecordIndex,
            Ma2fileRecordID.Def recordType,
            string reason)
        {
            return new ShlChartError
            {
                ChartPath = chartPath ?? string.Empty,
                RecordOrdinal = zeroBasedRecordIndex + 1,
                RecordType = ShlCommand.GetRecordName(recordType),
                Reason = string.IsNullOrEmpty(reason) ? "invalid SHL record" : reason
            };
        }

        private static ShlChartError CreateResourceError(string chartPath, string reason)
        {
            return new ShlChartError
            {
                ChartPath = chartPath ?? string.Empty,
                RecordOrdinal = 0,
                RecordType = "RESOURCE",
                Reason = string.IsNullOrEmpty(reason) ? "SHL runtime is unavailable" : reason
            };
        }
    }
}
